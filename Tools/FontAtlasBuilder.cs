// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace InjusticeKorTools
{
    public class FontAtlasResult
    {
        public byte[] GfxBlob;
        public byte[] Dxt5Pixels;
        public int TexWidth;
        public int TexHeight;
        public int GlyphCount;
        public int UsedHeight;
        public byte[] PreviewAlpha; // grayscale 1 byte/px for optional PNG verification
    }

    public static class FontAtlasBuilder
    {
        /// <summary>
        /// Builds the complete Korean + ASCII + modern symbol glyph set (~2,535 chars), sorted ascending.
        /// Includes all 95 ASCII, all 2,350 KS X 1001 Hangul syllables, all 51 Korean Jamo,
        /// all glyphs from the 2014 patch, and modern punctuation (middot, smart quotes, TM, etc.).
        /// </summary>
        public static char[] BuildStandardKoreanCharset(HashSet<char> extraChars)
        {
            var set = new HashSet<char>();

            // 1. Printable ASCII (0x0020..0x007E)
            for (int c = 0x0020; c <= 0x007E; c++) set.Add((char)c);

            // 2. All 2,350 KS X 1001 Hangul syllables (EUC-KR 0xB0A1..0xC8FE)
            Encoding cp949 = Encoding.GetEncoding(949);
            byte[] pair = new byte[2];
            for (int hi = 0xB0; hi <= 0xC8; hi++)
            {
                for (int lo = 0xA1; lo <= 0xFE; lo++)
                {
                    pair[0] = (byte)hi;
                    pair[1] = (byte)lo;
                    string s = cp949.GetString(pair);
                    if (s.Length == 1 && s[0] >= 0xAC00 && s[0] <= 0xD7A3)
                        set.Add(s[0]);
                }
            }

            // 3. Korean Compatibility Jamo (ㄱ..ㅣ)
            for (int c = 0x3131; c <= 0x3163; c++) set.Add((char)c);

            // 4. Modern punctuation & Latin/UI symbols
            char[] extras = new char[] {
                '\u00A0', '\u00A9', '\u00AE', '\u00B0', '\u00B1', '\u00B7',
                '\u00C0', '\u00C7', '\u00CA', '\u00D7', '\u00E9', '\u00F1', '\u00F7', '\u00FC',
                '\u2013', '\u2014', '\u2018', '\u2019', '\u201C', '\u201D', '\u2022', '\u2026', '\u203B', '\u2122',
                '\u25A0', '\u25A1', '\u25B2', '\u25BC', '\u25C6', '\u25CB', '\u25CF', '\u2605', '\u2606',
                '\u3000', '\u3001', '\u3002', '\u300C', '\u300D', '\u300E', '\u300F',
                '\uFF01', '\uFF1A', '\uFF1F'
            };
            foreach (char c in extras) set.Add(c);

            if (extraChars != null)
            {
                foreach (char c in extraChars)
                {
                    if (c >= 0x0020 && c != 0xFFFD) set.Add(c);
                }
            }

            var list = new List<char>(set);
            list.Sort();
            return list.ToArray();
        }

        private class PackedGlyph
        {
            public char Char;
            public short AdvanceTwips;
            public bool HasInk;
            public int DstX, DstY, CellW, CellH;
            public float OrigPxX, OrigPxY;
            public float U1, V1, U2, V2, Ox, Oy;
            public byte[] Pixels; // CellW * CellH grayscale alpha
        }

        public static FontAtlasResult Build(
            string fontFamilyName,
            string fontWeightName,
            string swfFontName,
            string texFileName,
            int texWidth,
            int texHeight,
            int nominalSize,
            int padPixels,
            char[] charset)
        {
            FontWeight weight = FontWeights.SemiBold;
            if (string.Equals(fontWeightName, "Normal", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fontWeightName, "Regular", StringComparison.OrdinalIgnoreCase)) weight = FontWeights.Normal;
            else if (string.Equals(fontWeightName, "Medium", StringComparison.OrdinalIgnoreCase)) weight = FontWeights.Medium;
            else if (string.Equals(fontWeightName, "SemiBold", StringComparison.OrdinalIgnoreCase)) weight = FontWeights.SemiBold;
            else if (string.Equals(fontWeightName, "Bold", StringComparison.OrdinalIgnoreCase)) weight = FontWeights.Bold;

            var family = new FontFamily(fontFamilyName);
            var typeface = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);

            // Calibrated directly from official Injustice 1 ENG (NomSz=70), JPN (NomSz=75), SmallFonts (NomSz=30):
            // 1024 EM maps to NominalSize * (1024.0 / 1440.0) pixels!
            double emPx = nominalSize * (1024.0 / 1440.0);

            int scratchSize = Math.Max(96, (int)Math.Ceiling(emPx * 2.2));
            int drawX = scratchSize / 4;
            int drawY = scratchSize / 5;
            var rtb = new RenderTargetBitmap(scratchSize, scratchSize, 96, 96, PixelFormats.Pbgra32);
            byte[] bgra = new byte[scratchSize * scratchSize * 4];
            var dv = new DrawingVisual();
            var white = Brushes.White;

            var glyphs = new List<PackedGlyph>(charset.Length);

            foreach (char ch in charset)
            {
                string s = ch.ToString();
                var ft = new FormattedText(
                    s,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    emPx,
                    white,
                    1.0);

                double advPx = ft.WidthIncludingTrailingWhitespace;
                double baselinePx = ft.Baseline;
                int advTwipsInt = (int)Math.Round((advPx / emPx) * 20480.0);
                if (advTwipsInt > 32767) advTwipsInt = 32767;
                if (advTwipsInt < 0) advTwipsInt = 0;

                var pg = new PackedGlyph
                {
                    Char = ch,
                    AdvanceTwips = (short)advTwipsInt,
                    HasInk = false
                };

                if (!char.IsWhiteSpace(ch))
                {
                    using (DrawingContext dc = dv.RenderOpen())
                    {
                        dc.DrawText(ft, new Point(drawX, drawY));
                    }
                    rtb.Clear();
                    rtb.Render(dv);
                    rtb.CopyPixels(bgra, scratchSize * 4, 0);

                    int minX = scratchSize, minY = scratchSize, maxX = -1, maxY = -1;
                    for (int y = 0; y < scratchSize; y++)
                    {
                        int row = y * scratchSize * 4;
                        for (int x = 0; x < scratchSize; x++)
                        {
                            byte a = bgra[row + x * 4 + 3];
                            if (a > 0)
                            {
                                if (x < minX) minX = x;
                                if (x > maxX) maxX = x;
                                if (y < minY) minY = y;
                                if (y > maxY) maxY = y;
                            }
                        }
                    }

                    if (maxX >= minX && maxY >= minY)
                    {
                        int inkW = maxX - minX + 1;
                        int inkH = maxY - minY + 1;
                        int cellW = inkW + padPixels * 2;
                        int cellH = inkH + padPixels * 2;
                        byte[] pix = new byte[cellW * cellH];

                        for (int y = 0; y < inkH; y++)
                        {
                            int srcRow = (minY + y) * scratchSize * 4;
                            int dstRow = (y + padPixels) * cellW + padPixels;
                            for (int x = 0; x < inkW; x++)
                            {
                                pix[dstRow + x] = bgra[srcRow + (minX + x) * 4 + 3];
                            }
                        }

                        pg.HasInk = true;
                        pg.CellW = cellW;
                        pg.CellH = cellH;
                        pg.Pixels = pix;
                        // Local baseline origin relative to cell top-left (minX - padPixels, minY - padPixels)
                        pg.OrigPxX = (float)(drawX - (minX - padPixels));
                        pg.OrigPxY = (float)((drawY + baselinePx) - (minY - padPixels));
                    }
                }

                glyphs.Add(pg);
            }

            // Pack glyphs into TexWidth x TexHeight sorted by CellH descending (row-shelf packing, 4px block aligned!)
            var packOrder = new List<PackedGlyph>();
            foreach (var g in glyphs) if (g.HasInk) packOrder.Add(g);
            packOrder.Sort((a, b) =>
            {
                int cmp = b.CellH.CompareTo(a.CellH);
                return cmp != 0 ? cmp : b.CellW.CompareTo(a.CellW);
            });

            byte[] atlasAlpha = new byte[texWidth * texHeight];
            int curX = 0, curY = 0, rowH = 0;

            foreach (var g in packOrder)
            {
                // 4-pixel alignment ensures adjacent glyphs NEVER share a 4x4 DXT5 block (zero bleed!)
                int alignedW = (g.CellW + 3) & ~3;
                int alignedH = (g.CellH + 3) & ~3;

                if (curX + alignedW > texWidth)
                {
                    curX = 0;
                    curY += rowH;
                    rowH = 0;
                }
                if (curY + alignedH > texHeight)
                {
                    throw new InvalidOperationException(
                        string.Format("Font atlas overflow at {0}x{1} (NominalSize={2}, packed {3}/{4} glyphs). Increase texture size or reduce NominalSize.",
                            texWidth, texHeight, nominalSize, packOrder.IndexOf(g), packOrder.Count));
                }

                g.DstX = curX;
                g.DstY = curY;

                // Blit pixels into atlasAlpha
                for (int y = 0; y < g.CellH; y++)
                {
                    Buffer.BlockCopy(g.Pixels, y * g.CellW, atlasAlpha, (curY + y) * texWidth + curX, g.CellW);
                }

                // Compute exact Tag 1002 normalized UV bounds & baseline UV origin
                g.U1 = g.DstX / (float)texWidth;
                g.V1 = g.DstY / (float)texHeight;
                g.U2 = (g.DstX + g.CellW) / (float)texWidth;
                g.V2 = (g.DstY + g.CellH) / (float)texHeight;
                g.Ox = (g.DstX + g.OrigPxX) / (float)texWidth;
                g.Oy = (g.DstY + g.OrigPxY) / (float)texHeight;

                curX += alignedW;
                if (alignedH > rowH) rowH = alignedH;
            }

            int usedHeight = curY + rowH;

            // Encode atlasAlpha -> PF_DXT5 (BC3): 16 bytes per 4x4 block (1 byte/pixel total)
            byte[] dxt5 = EncodeDxt5AlphaWhite(atlasAlpha, texWidth, texHeight);

            // Build Scaleform GFx 4.01 stripped SWF/GFX blob matching official ui_c_inGameFonts_jpn.xxx!
            byte[] gfx = BuildStrippedGfx(
                swfFontName,
                texFileName,
                texWidth,
                texHeight,
                (byte)padPixels,
                (ushort)nominalSize,
                glyphs);

            return new FontAtlasResult
            {
                GfxBlob = gfx,
                Dxt5Pixels = dxt5,
                TexWidth = texWidth,
                TexHeight = texHeight,
                GlyphCount = glyphs.Count,
                UsedHeight = usedHeight,
                PreviewAlpha = atlasAlpha
            };
        }

        private static byte[] EncodeDxt5AlphaWhite(byte[] alpha, int width, int height)
        {
            int bxCount = width / 4;
            int byCount = height / 4;
            byte[] outBuf = new byte[bxCount * byCount * 16];
            int[] pal = new int[8];
            byte[] blk = new byte[16];

            int outPos = 0;
            for (int by = 0; by < byCount; by++)
            {
                int yBase = by * 4;
                for (int bx = 0; bx < bxCount; bx++)
                {
                    int xBase = bx * 4;
                    byte minA = 255, maxA = 0;
                    int idx = 0;
                    for (int py = 0; py < 4; py++)
                    {
                        int row = (yBase + py) * width + xBase;
                        for (int px = 0; px < 4; px++)
                        {
                            byte a = alpha[row + px];
                            blk[idx++] = a;
                            if (a < minA) minA = a;
                            if (a > maxA) maxA = a;
                        }
                    }

                    if (maxA == 0)
                    {
                        // Completely transparent 4x4 block: all 16 bytes remain 0x00
                        outPos += 16;
                        continue;
                    }

                    outBuf[outPos] = maxA;
                    outBuf[outPos + 1] = minA;

                    ulong bits = 0;
                    if (maxA > minA)
                    {
                        pal[0] = maxA;
                        pal[1] = minA;
                        pal[2] = (6 * maxA + 1 * minA) / 7;
                        pal[3] = (5 * maxA + 2 * minA) / 7;
                        pal[4] = (4 * maxA + 3 * minA) / 7;
                        pal[5] = (3 * maxA + 4 * minA) / 7;
                        pal[6] = (2 * maxA + 5 * minA) / 7;
                        pal[7] = (1 * maxA + 6 * minA) / 7;

                        for (int i = 0; i < 16; i++)
                        {
                            int av = blk[i];
                            int bestIdx = 0;
                            int bestErr = Math.Abs(av - pal[0]);
                            for (int p = 1; p < 8; p++)
                            {
                                int err = Math.Abs(av - pal[p]);
                                if (err < bestErr)
                                {
                                    bestErr = err;
                                    bestIdx = p;
                                }
                            }
                            bits |= ((ulong)bestIdx) << (i * 3);
                        }
                    }

                    for (int k = 0; k < 6; k++)
                    {
                        outBuf[outPos + 2 + k] = (byte)((bits >> (k * 8)) & 0xFF);
                    }

                    // Color block: solid pure white RGB (0xFFFF, 0xFFFF, indices=0)
                    outBuf[outPos + 8] = 0xFF;
                    outBuf[outPos + 9] = 0xFF;
                    outBuf[outPos + 10] = 0xFF;
                    outBuf[outPos + 11] = 0xFF;
                    // bytes 12..15 = 0x00000000

                    outPos += 16;
                }
            }

            return outBuf;
        }

        private static void WriteTag(BinaryWriter bw, int tagCode, byte[] payload)
        {
            int len = payload.Length;
            if (len < 63)
            {
                ushort hdr = (ushort)((tagCode << 6) | len);
                bw.Write(hdr);
            }
            else
            {
                ushort hdr = (ushort)((tagCode << 6) | 0x3F);
                bw.Write(hdr);
                bw.Write(len);
            }
            if (len > 0) bw.Write(payload);
        }

        private static byte[] BuildStrippedGfx(
            string swfFontName,
            string texFileName,
            int texWidth,
            int texHeight,
            byte padPixels,
            ushort nominalSize,
            List<PackedGlyph> glyphs)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                // GFX header (8 bytes) + SWF Rect/FPS/Frames (13 bytes, matching official ui_c_inGameFonts_jpn.xxx)
                bw.Write((byte)'G');
                bw.Write((byte)'F');
                bw.Write((byte)'X');
                bw.Write((byte)11); // SWF v11 (exact match to JPN)
                bw.Write((uint)0);  // FileLength placeholder @ offset 4

                // Exact JPN SWF Stage RECT (9 bytes: 1280x720) + FPS 60.0 (00 3C) + FrameCount 1 (01 00)
                bw.Write(new byte[] { 0x80, 0x00, 0x03, 0x20, 0x00, 0x00, 0x01, 0xC2, 0x00 });
                bw.Write((ushort)0x3C00); // 60 fps (15360/256)
                bw.Write((ushort)1);      // 1 frame

                // Tag 1000: ExporterInfo (exact byte-for-byte structure from official ui_c_inGameFonts_jpn.xxx)
                using (var tms = new MemoryStream())
                using (var tbw = new BinaryWriter(tms))
                {
                    tbw.Write((ushort)0x0401);     // GFx Exporter Version 4.01
                    tbw.Write((uint)0x00000011);   // Bit 0 = Stripped glyph shapes, Bit 4 = HasFontTextureInfo
                    tbw.Write((ushort)13);         // BitmapFmt = 13 (TGA / External Texture)
                    tbw.Write((byte)0);            // PrefixLen = 0
                    byte[] swfNameBytes = Encoding.ASCII.GetBytes("ui_c_inGameFonts_kor");
                    tbw.Write((byte)swfNameBytes.Length); // SwfNameLen = 20
                    tbw.Write(swfNameBytes);
                    tbw.Write((ushort)0);          // CodeOffsets = 0
                    WriteTag(bw, 1000, tms.ToArray());
                }

                // Tag 69: FileAttributes
                WriteTag(bw, 69, new byte[4]);

                // Tag 9: SetBackgroundColor (FF 00 FF, exact match to JPN)
                WriteTag(bw, 9, new byte[] { 0xFF, 0x00, 0xFF });

                // Tag 63: DebugID (16-byte GUID)
                WriteTag(bw, 63, Guid.NewGuid().ToByteArray());

                // Tag 75: DefineFont3 (GFx stripped layout, exact match to official JPN!)
                using (var tms = new MemoryStream())
                using (var tbw = new BinaryWriter(tms))
                {
                    tbw.Write((ushort)1);    // FontID = 1
                    tbw.Write((byte)0x84);   // Flags = HasLayout (0x80) | WideCodes (0x04)
                    tbw.Write((byte)1);      // LanguageCode = 1
                    byte[] nameBytes = Encoding.UTF8.GetBytes(swfFontName + "\0");
                    tbw.Write((byte)nameBytes.Length);
                    tbw.Write(nameBytes);
                    tbw.Write((ushort)glyphs.Count);

                    // GFx stripped glyph shape table header: 00 00 04 00 (exact match to JPN!)
                    tbw.Write((ushort)0);
                    tbw.Write((ushort)4);

                    // CodeTable (sorted uint16 code points)
                    foreach (var g in glyphs) tbw.Write((ushort)g.Char);

                    // FontLayout: Ascent, Descent, Leading (calibrated directly to official JPN Futura_with_Japanese!)
                    tbw.Write((short)19840); // Ascent  = 992 EM
                    tbw.Write((short)4420);  // Descent = 221 EM
                    tbw.Write((short)3780);  // Leading = 189 EM

                    // FontAdvanceTable
                    foreach (var g in glyphs) tbw.Write(g.AdvanceTwips);

                    // FontBoundsTable: empty 2-byte SWF RECT (08 00) per glyph (exact match to JPN!)
                    for (int i = 0; i < glyphs.Count; i++) tbw.Write((ushort)0x0008);

                    // KerningCount = 0
                    tbw.Write((ushort)0);

                    WriteTag(bw, 75, tms.ToArray());
                }

                // Tag 1002: FontTextureInfo (exact match to official JPN!)
                using (var tms = new MemoryStream())
                using (var tbw = new BinaryWriter(tms))
                {
                    tbw.Write((uint)0x00060000); // TexID (exact match to JPN!)
                    tbw.Write((ushort)13);       // TexFormat = 13 (exact match to JPN!)
                    byte[] fnBytes = Encoding.ASCII.GetBytes(texFileName);
                    tbw.Write((byte)fnBytes.Length);
                    tbw.Write(fnBytes);
                    tbw.Write((ushort)texWidth);
                    tbw.Write((ushort)texHeight);
                    tbw.Write(padPixels);
                    tbw.Write(nominalSize);
                    tbw.Write((ushort)glyphs.Count);

                    // 24 bytes per texture glyph: U1, V1, U2, V2, Ox, Oy
                    foreach (var g in glyphs)
                    {
                        tbw.Write(g.U1);
                        tbw.Write(g.V1);
                        tbw.Write(g.U2);
                        tbw.Write(g.V2);
                        tbw.Write(g.Ox);
                        tbw.Write(g.Oy);
                    }

                    // FontMap: NumFonts(1), FontID(1), NumEntries(N), pairs of (FontGlyphIdx, TexGlyphIdx)
                    tbw.Write((ushort)1);
                    tbw.Write((ushort)1);
                    tbw.Write((ushort)glyphs.Count);
                    for (int i = 0; i < glyphs.Count; i++)
                    {
                        tbw.Write((ushort)i);
                        tbw.Write((ushort)i);
                    }

                    WriteTag(bw, 1002, tms.ToArray());
                }

                // Tag 56: ExportAssets (1 = swfFontName)
                using (var tms = new MemoryStream())
                using (var tbw = new BinaryWriter(tms))
                {
                    tbw.Write((ushort)1);
                    tbw.Write((ushort)1);
                    tbw.Write(Encoding.ASCII.GetBytes(swfFontName + "\0"));
                    WriteTag(bw, 56, tms.ToArray());
                }

                // Tag 1: ShowFrame
                WriteTag(bw, 1, new byte[0]);
                // Tag 0: End
                WriteTag(bw, 0, new byte[0]);

                byte[] result = ms.ToArray();
                byte[] lenBytes = BitConverter.GetBytes((uint)result.Length);
                Array.Copy(lenBytes, 0, result, 4, 4);
                return result;
            }
        }
    }
}
