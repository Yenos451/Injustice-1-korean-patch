// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace InjusticeKorTools
{
    public class CoalescedEntry
    {
        public string Path;
        public string Content;
        public bool IsUnicode;
    }

    public class ValidationIssue
    {
        public string Severity; // ERROR, WARN
        public string File;
        public string Section;
        public string Key;
        public string Message;
    }

    public static class InjusticeCore
    {
        // AES-256-ECB key is loaded dynamically at runtime from the user's own Injustice.exe
        // (located 32 bytes before the standard FIPS-197 AES Te0 lookup table).
        // Zero proprietary game keys or binaries are hardcoded in this source file.
        private static byte[] _aesKey = null;

        // Public FIPS-197 AES Te0 table prefix (16 bytes) used to locate the key in Injustice.exe
        private static readonly byte[] AesTe0Sig = new byte[] {
            0xA5, 0x63, 0x63, 0xC6, 0x84, 0x7C, 0x7C, 0xF8,
            0x99, 0x77, 0x77, 0xEE, 0x8D, 0x7B, 0x7B, 0xF6
        };

        public static void SetAesKey(byte[] key)
        {
            if (key == null || key.Length != 32)
                throw new ArgumentException("AES-256 key must be exactly 32 bytes.");
            _aesKey = (byte[])key.Clone();
        }

        public static bool IsAesKeyLoaded { get { return _aesKey != null && _aesKey.Length == 32; } }

        private static bool VerifyCandidateKey(byte[] candidateKey, byte[] coalescedSample16)
        {
            if (coalescedSample16 == null || coalescedSample16.Length < 16) return true;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = candidateKey;
                byte[] dec = new byte[16];
                using (var d = aes.CreateDecryptor())
                    d.TransformBlock(coalescedSample16, 0, 16, dec, 0);
                int numStrings = BitConverter.ToInt32(dec, 0);
                int firstLen = BitConverter.ToInt32(dec, 4);
                // Coalesced containers store an even string count (e.g. 4..200) followed by a valid FString length
                return (numStrings >= 2 && numStrings <= 500 && (numStrings % 2) == 0 &&
                        Math.Abs(firstLen) >= 4 && Math.Abs(firstLen) <= 512);
            }
        }

        /// <summary>
        /// Dynamically locates the 32-byte AES-256 key from the user's legally owned Injustice.exe.
        /// Optionally verifies the key against a 16-byte sample from Config\Coalesced.ini.
        /// </summary>
        public static void InitAesKeyFromExe(string exePath, string coalescedSamplePath = null)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                throw new FileNotFoundException("Injustice.exe not found for dynamic key initialization.", exePath);

            byte[] sample16 = null;
            if (!string.IsNullOrEmpty(coalescedSamplePath) && File.Exists(coalescedSamplePath))
            {
                using (var fs = File.OpenRead(coalescedSamplePath))
                {
                    if (fs.Length >= 16)
                    {
                        sample16 = new byte[16];
                        fs.Read(sample16, 0, 16);
                    }
                }
            }

            byte[] exeBytes = File.ReadAllBytes(exePath);
            byte[] execMainTail = Encoding.ASCII.GetBytes("execMain\0\0");
            int limit = exeBytes.Length - AesTe0Sig.Length;

            for (int i = 64; i <= limit; i++)
            {
                if (exeBytes[i] != 0xA5 || exeBytes[i + 1] != 0x63 || exeBytes[i + 2] != 0x63 || exeBytes[i + 3] != 0xC6)
                    continue;

                bool sigMatch = true;
                for (int j = 4; j < AesTe0Sig.Length; j++)
                {
                    if (exeBytes[i + j] != AesTe0Sig[j]) { sigMatch = false; break; }
                }
                if (!sigMatch) continue;

                byte[] cand = new byte[32];
                Array.Copy(exeBytes, i - 32, cand, 0, 32);

                if (sample16 != null)
                {
                    if (VerifyCandidateKey(cand, sample16))
                    {
                        _aesKey = cand;
                        return;
                    }
                }
                else
                {
                    bool tailMatch = true;
                    int tailStart = i - 32 - execMainTail.Length;
                    for (int k = 0; k < execMainTail.Length; k++)
                    {
                        if (exeBytes[tailStart + k] != execMainTail[k]) { tailMatch = false; break; }
                    }
                    if (tailMatch)
                    {
                        _aesKey = cand;
                        return;
                    }
                }
            }

            throw new InvalidOperationException("Failed to locate AES-256 table inside Injustice.exe. Ensure you have the Steam PC Ultimate Edition.");
        }

        private static byte[] RequireAesKey()
        {
            if (_aesKey == null || _aesKey.Length != 32)
                throw new InvalidOperationException("AES-256 key is not initialized. Call InjusticeCore.InitAesKeyFromExe(injusticeExePath) first.");
            return _aesKey;
        }

        // =========================================================================
        // 1. AES-256-ECB Coalesced Container (.ini / .eng / .kor / .jpn)
        // =========================================================================

        public static byte[] DecryptAes256Ecb(byte[] data)
        {
            byte[] key = RequireAesKey();
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = key;
                int n = (data.Length / 16) * 16;
                byte[] outBuf = new byte[n];
                using (var dec = aes.CreateDecryptor())
                {
                    dec.TransformBlock(data, 0, n, outBuf, 0);
                }
                return outBuf;
            }
        }

        public static byte[] EncryptAes256Ecb(byte[] plain)
        {
            byte[] key = RequireAesKey();
            int paddedLen = ((plain.Length + 15) / 16) * 16;
            byte[] padded = new byte[paddedLen];
            Array.Copy(plain, 0, padded, 0, plain.Length);
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = key;
                byte[] outBuf = new byte[paddedLen];
                using (var enc = aes.CreateEncryptor())
                {
                    enc.TransformBlock(padded, 0, paddedLen, outBuf, 0);
                }
                return outBuf;
            }
        }

        private static string ReadFString(byte[] data, ref int pos, out bool isUnicode)
        {
            int len = BitConverter.ToInt32(data, pos);
            pos += 4;
            if (len == 0)
            {
                isUnicode = false;
                return "";
            }
            if (len > 0)
            {
                isUnicode = false;
                string s = Encoding.ASCII.GetString(data, pos, len - 1);
                pos += len;
                return s;
            }
            else
            {
                isUnicode = true;
                int chars = -len;
                string s = Encoding.Unicode.GetString(data, pos, (chars - 1) * 2);
                pos += chars * 2;
                return s;
            }
        }

        private static void WriteFString(BinaryWriter bw, string s, bool forceUnicode)
        {
            if (string.IsNullOrEmpty(s))
            {
                bw.Write(0);
                return;
            }
            bool useUnicode = forceUnicode;
            if (!useUnicode)
            {
                foreach (char c in s)
                {
                    if (c > 127) { useUnicode = true; break; }
                }
            }
            if (!useUnicode)
            {
                byte[] b = Encoding.ASCII.GetBytes(s);
                bw.Write(b.Length + 1);
                bw.Write(b);
                bw.Write((byte)0);
            }
            else
            {
                byte[] b = Encoding.Unicode.GetBytes(s);
                bw.Write(-(s.Length + 1));
                bw.Write(b);
                bw.Write((ushort)0);
            }
        }

        public static List<CoalescedEntry> UnpackCoalesced(string path)
        {
            byte[] dec = DecryptAes256Ecb(File.ReadAllBytes(path));
            var list = new List<CoalescedEntry>();
            int pos = 0;
            int numStrings = BitConverter.ToInt32(dec, pos);
            pos += 4;
            for (int i = 0; i < numStrings / 2; i++)
            {
                bool u1, u2;
                string fn = ReadFString(dec, ref pos, out u1);
                string body = ReadFString(dec, ref pos, out u2);
                list.Add(new CoalescedEntry { Path = fn, Content = body, IsUnicode = u1 || u2 });
            }
            return list;
        }

        public static void PackCoalesced(string outPath, List<CoalescedEntry> entries)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(entries.Count * 2);
                foreach (var e in entries)
                {
                    WriteFString(bw, e.Path, e.IsUnicode);
                    WriteFString(bw, e.Content, e.IsUnicode);
                }
                bw.Flush();
                byte[] enc = EncryptAes256Ecb(ms.ToArray());
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
                File.WriteAllBytes(outPath, enc);
            }
        }

        // =========================================================================
        // 2. DLC .eni Cipher (Exact Injustice.exe VA 0x004364F0 involution)
        // =========================================================================

        private static uint BitRev32(uint x)
        {
            uint r = 0;
            for (int i = 0; i < 32; i++)
                if ((x & (1u << i)) != 0) r |= 1u << (31 - i);
            return r;
        }

        private static ushort BitRev16(ushort x)
        {
            ushort r = 0;
            for (int i = 0; i < 16; i++)
                if ((x & (1 << i)) != 0) r |= (ushort)(1 << (15 - i));
            return r;
        }

        private static byte BitRev8(byte x)
        {
            byte r = 0;
            for (int i = 0; i < 8; i++)
                if ((x & (1 << i)) != 0) r |= (byte)(1 << (7 - i));
            return r;
        }

        public static byte[] TransformEni(byte[] src)
        {
            byte[] dst = new byte[src.Length];
            int i = 0;
            while (src.Length - i >= 4)
            {
                uint v = BitConverter.ToUInt32(src, i);
                uint t = BitRev32(~v);
                dst[i]     = (byte)(t & 0xFF);
                dst[i + 1] = (byte)((t >> 8) & 0xFF);
                dst[i + 2] = (byte)((t >> 16) & 0xFF);
                dst[i + 3] = (byte)((t >> 24) & 0xFF);
                i += 4;
            }
            if (src.Length - i >= 2)
            {
                ushort v = BitConverter.ToUInt16(src, i);
                ushort t = BitRev16((ushort)~v);
                dst[i]     = (byte)(t & 0xFF);
                dst[i + 1] = (byte)((t >> 8) & 0xFF);
                i += 2;
            }
            if (src.Length - i >= 1)
            {
                dst[i] = BitRev8((byte)~src[i]);
            }
            return dst;
        }

        public static string DecodeEniFile(string path, out string detectedEncoding)
        {
            byte[] raw = TransformEni(File.ReadAllBytes(path));
            if (raw.Length >= 2 && raw[0] == 0xFF && raw[1] == 0xFE)
            {
                detectedEncoding = "UTF-16LE";
                return Encoding.Unicode.GetString(raw, 2, raw.Length - 2);
            }
            if (raw.Length >= 2 && raw[0] == 0xFE && raw[1] == 0xFF)
            {
                detectedEncoding = "UTF-16BE";
                return Encoding.BigEndianUnicode.GetString(raw, 2, raw.Length - 2);
            }
            detectedEncoding = "Windows-1252";
            return Encoding.GetEncoding(1252).GetString(raw);
        }

        public static void EncodeEniFile(string outPath, string text, bool forceUnicode)
        {
            bool hasNonAscii = forceUnicode;
            if (!hasNonAscii)
            {
                foreach (char c in text) if (c > 127) { hasNonAscii = true; break; }
            }
            byte[] plain;
            if (hasNonAscii)
            {
                // CRITICAL: Injustice.exe Unicode .eni loader (VA 0x004634D0..0x00463519) accepts both FF FE
                // and FE FF BOMs, but UNCONDITIONALLY byte-swaps every UTF-16 code unit (console big-endian port quirk).
                // Therefore DLC .eni files MUST be UTF-16BE (FE FF) on disk so the engine byte-swaps them into valid UTF-16LE!
                byte[] body = Encoding.BigEndianUnicode.GetBytes(text);
                plain = new byte[body.Length + 2];
                plain[0] = 0xFE;
                plain[1] = 0xFF;
                Array.Copy(body, 0, plain, 2, body.Length);
            }
            else
            {
                plain = Encoding.ASCII.GetBytes(text);
            }
            byte[] enc = TransformEni(plain);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            File.WriteAllBytes(outPath, enc);
        }

        // =========================================================================
        // 3. UE3 KORE Font Package (.xxx) Decompress, Extract GFX, Build _kor.xxx
        // =========================================================================

        private static byte[] DecompressZlib(byte[] src, int off, int len, int expected)
        {
            using (var ms = new MemoryStream(src, off + 2, len - 2))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            {
                byte[] outb = new byte[expected];
                int total = 0;
                while (total < expected)
                {
                    int r = ds.Read(outb, total, expected - total);
                    if (r <= 0) break;
                    total += r;
                }
                return outb;
            }
        }

        public static byte[] DecompressUpk(byte[] src)
        {
            uint pkgFlags = BitConverter.ToUInt32(src, 0x1D);
            if ((pkgFlags & 0x02000000u) == 0)
            {
                byte[] copy = new byte[src.Length];
                Array.Copy(src, copy, src.Length);
                return copy;
            }

            int nameOff = BitConverter.ToInt32(src, 0x25);
            int chunkCount = BitConverter.ToInt32(src, 0x71);
            int maxUncomp = 0;
            for (int i = 0; i < chunkCount; i++)
            {
                int uo = BitConverter.ToInt32(src, 0x75 + i * 16);
                int us = BitConverter.ToInt32(src, 0x75 + i * 16 + 4);
                if (uo + us > maxUncomp) maxUncomp = uo + us;
            }

            byte[] uncomp = new byte[maxUncomp];
            // Copy header prefix up to CompressionFlags (0x6D)
            Array.Copy(src, 0, uncomp, 0, 0x6D);
            // Clear Compressed flag in PkgFlags
            uint newFlags = pkgFlags & ~0x02000000u;
            Array.Copy(BitConverter.GetBytes(newFlags), 0, uncomp, 0x1D, 4);
            // CompressionFlags = 0, CompressedChunks.Count = 0
            Array.Clear(uncomp, 0x6D, 8);
            // Shift remaining header fields after chunk table back to 0x75, zero-padding up to nameOff
            int tailSrcStart = 0x75 + chunkCount * 16;
            int tailLen = nameOff - tailSrcStart;
            if (tailLen > 0)
            {
                Array.Copy(src, tailSrcStart, uncomp, 0x75, tailLen);
            }

            // Decompress all chunks into their uncompressed offsets
            for (int i = 0; i < chunkCount; i++)
            {
                int uo = BitConverter.ToInt32(src, 0x75 + i * 16);
                int co = BitConverter.ToInt32(src, 0x75 + i * 16 + 8);
                int p = co + 4; // skip 0x9E2A83C1
                int blkSz = BitConverter.ToInt32(src, p); p += 4;
                p += 4; // sumComp
                int sumU = BitConverter.ToInt32(src, p); p += 4;
                int numBlks = (sumU + blkSz - 1) / blkSz;
                int[] bComp = new int[numBlks];
                int[] bUncomp = new int[numBlks];
                for (int b = 0; b < numBlks; b++)
                {
                    bComp[b] = BitConverter.ToInt32(src, p); p += 4;
                    bUncomp[b] = BitConverter.ToInt32(src, p); p += 4;
                }
                int dstOff = uo;
                for (int b = 0; b < numBlks; b++)
                {
                    byte[] dec = DecompressZlib(src, p, bComp[b], bUncomp[b]);
                    Array.Copy(dec, 0, uncomp, dstOff, dec.Length);
                    p += bComp[b];
                    dstOff += bUncomp[b];
                }
            }
            return uncomp;
        }

        public static byte[] ExtractGfxFromOriginalXxx(string origXxxPath)
        {
            byte[] xxx = File.ReadAllBytes(origXxxPath);
            // In Original_Files\Asset\ui_c_inGameFonts.xxx, the Korean DefineFont3 SWF is at 0xF2B40
            int gfxOff = 0xF2B40;
            if (xxx[gfxOff] != 'G' || xxx[gfxOff + 1] != 'F' || xxx[gfxOff + 2] != 'X')
                throw new InvalidDataException("Expected GFX header at 0xF2B40 in " + origXxxPath);
            int gfxLen = BitConverter.ToInt32(xxx, gfxOff + 4);
            byte[] gfx = new byte[gfxLen];
            Array.Copy(xxx, gfxOff, gfx, 0, gfxLen);
            return gfx;
        }

        /// <summary>
        /// Builds a clean, zero-dead-data ui_c_inGameFonts_kor.xxx using Vanilla ui_c_inGameFonts_jpn.xxx
        /// as the official localized CJK package template and injecting the specified Scaleform GFX blob.
        /// </summary>
        public static void BuildKorFontPackage(string vanillaJpnXxxPath, byte[] gfxBlob, string outKorXxxPath)
        {
            byte[] jpnUncomp = DecompressUpk(File.ReadAllBytes(vanillaJpnXxxPath));

            int nameCount = BitConverter.ToInt32(jpnUncomp, 0x21);
            int nameOff = BitConverter.ToInt32(jpnUncomp, 0x25);
            int expCount = BitConverter.ToInt32(jpnUncomp, 0x29);
            int expOff = BitConverter.ToInt32(jpnUncomp, 0x2D);

            if (expCount != 4)
                throw new InvalidDataException("Expected 4 exports in ui_c_inGameFonts_jpn.xxx template, found " + expCount);

            // 1. Rename ui_c_inGameFonts_jpn -> ui_c_inGameFonts_kor & _jpn_F0 -> _kor_F0 in NameTable (exact same length!)
            int np = nameOff;
            int renamed = 0;
            for (int i = 0; i < nameCount; i++)
            {
                int slen = BitConverter.ToInt32(jpnUncomp, np);
                np += 4;
                string s = Encoding.ASCII.GetString(jpnUncomp, np, slen - 1);
                if (s == "ui_c_inGameFonts_jpn")
                {
                    byte[] rep = Encoding.ASCII.GetBytes("ui_c_inGameFonts_kor");
                    Array.Copy(rep, 0, jpnUncomp, np, rep.Length);
                    renamed++;
                }
                else if (s == "ui_c_inGameFonts_jpn_F0")
                {
                    byte[] rep = Encoding.ASCII.GetBytes("ui_c_inGameFonts_kor_F0");
                    Array.Copy(rep, 0, jpnUncomp, np, rep.Length);
                    renamed++;
                }
                np += slen + 8;
            }
            if (renamed != 2)
                throw new InvalidDataException("Expected to rename 2 JPN font names, renamed " + renamed);

            // 2. Read the 4 export entries (each entry in jpn template: Exp[1]=72 bytes with gen=1, Exp[2..4]=68 bytes with gen=0)
            // Exact verified offsets in decompressed ui_c_inGameFonts_jpn.xxx (each entry is 68 + genCnt*4 bytes):
            //   Exp[1] @ 0x754 (size=68): SerialSize @ +36 (8),        SerialOff @ +40 (0x874)
            //   Exp[2] @ 0x798 (size=68): SerialSize @ +36 (0x4320),   SerialOff @ +40 (0x87C)    <-- SwfMovie
            //   Exp[3] @ 0x7DC (size=68): SerialSize @ +36 (0x10012C), SerialOff @ +40 (0x4B9C)   <-- Texture2D
            //   Exp[4] @ 0x820 (size=68): SerialSize @ +36 (0x2C),     SerialOff @ +40 (0x104CC8) <-- CombinedReferencer
            int[] expStarts = new int[4];
            int ep = expOff;
            for (int i = 0; i < 4; i++)
            {
                expStarts[i] = ep;
                int genCnt = BitConverter.ToInt32(jpnUncomp, ep + 52);
                ep += 68 + genCnt * 4;
            }

            int exp1Off = BitConverter.ToInt32(jpnUncomp, expStarts[0] + 40);
            int exp1Sz  = BitConverter.ToInt32(jpnUncomp, expStarts[0] + 36);
            int exp2Off = BitConverter.ToInt32(jpnUncomp, expStarts[1] + 40);
            int exp3Off = BitConverter.ToInt32(jpnUncomp, expStarts[2] + 40);
            int exp3Sz  = BitConverter.ToInt32(jpnUncomp, expStarts[2] + 36);
            int exp4Off = BitConverter.ToInt32(jpnUncomp, expStarts[3] + 40);
            int exp4Sz  = BitConverter.ToInt32(jpnUncomp, expStarts[3] + 36);

            // 3. Build new Exp[2] SwfMovie payload: 28-byte UE3 RawData ArrayProperty header + gfxBlob + 8-byte None footer
            byte[] newExp2;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(18); bw.Write(0); // RawData FName (index 18)
                bw.Write(2);  bw.Write(0); // ArrayProperty FName (index 2)
                bw.Write(gfxBlob.Length + 4); // Property size
                bw.Write(0);                  // Array index
                bw.Write(gfxBlob.Length);     // Array count
                bw.Write(gfxBlob);
                bw.Write(15); bw.Write(0);    // None FName (index 15)
                bw.Flush();
                newExp2 = ms.ToArray();
            }

            // 4. Assemble clean output package with updated offsets
            int newExp2Off = exp2Off; // right after Exp[1] (0x87C)
            int newExp3Off = newExp2Off + newExp2.Length;
            int newExp4Off = newExp3Off + exp3Sz;
            int totalSize  = newExp4Off + exp4Sz;

            byte[] outPkg = new byte[totalSize];
            // Copy header + Exp[1] verbatim (0 .. exp2Off)
            Array.Copy(jpnUncomp, 0, outPkg, 0, exp2Off);
            // Update Exp[2], Exp[3], Exp[4] sizes/offsets in Export Table
            Array.Copy(BitConverter.GetBytes(newExp2.Length), 0, outPkg, expStarts[1] + 36, 4);
            Array.Copy(BitConverter.GetBytes(newExp2Off),     0, outPkg, expStarts[1] + 40, 4);
            Array.Copy(BitConverter.GetBytes(newExp3Off),     0, outPkg, expStarts[2] + 40, 4);
            Array.Copy(BitConverter.GetBytes(newExp4Off),     0, outPkg, expStarts[3] + 40, 4);
            // Write Exp[2], Exp[3], Exp[4] payloads cleanly back-to-back
            Array.Copy(newExp2,   0,       outPkg, newExp2Off, newExp2.Length);
            Array.Copy(jpnUncomp, exp3Off, outPkg, newExp3Off, exp3Sz);
            Array.Copy(jpnUncomp, exp4Off, outPkg, newExp4Off, exp4Sz);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outKorXxxPath)));
            File.WriteAllBytes(outKorXxxPath, outPkg);
        }

        /// <summary>
        /// Builds a modernized v2 GPU Texture Atlas ui_c_inGameFonts_kor.xxx using Vanilla ui_c_inGameFonts_jpn.xxx
        /// as the exact official template, injecting BOTH our stripped GPU-atlas SwfMovie (Tag 75 + Tag 1002)
        /// AND our custom PF_DXT5 Texture2D atlas with all FByteBulkData file offsets recalculated accurately!
        /// </summary>
        public static void BuildKorFontPackageV2(
            string vanillaJpnXxxPath,
            byte[] gfxBlob,
            byte[] dxt5Pixels,
            int texW,
            int texH,
            string outKorXxxPath)
        {
            if (dxt5Pixels.Length != texW * texH)
                throw new ArgumentException("PF_DXT5 pixel buffer length must equal texW * texH (1 byte/px).");

            byte[] jpnUncomp = DecompressUpk(File.ReadAllBytes(vanillaJpnXxxPath));

            int nameCount = BitConverter.ToInt32(jpnUncomp, 0x21);
            int nameOff = BitConverter.ToInt32(jpnUncomp, 0x25);
            int expCount = BitConverter.ToInt32(jpnUncomp, 0x29);
            int expOff = BitConverter.ToInt32(jpnUncomp, 0x2D);

            if (expCount != 4)
                throw new InvalidDataException("Expected 4 exports in ui_c_inGameFonts_jpn.xxx template, found " + expCount);

            // 1. Rename ui_c_inGameFonts_jpn -> ui_c_inGameFonts_kor & _jpn_F0 -> _kor_F0 in NameTable (same byte length!)
            int np = nameOff;
            int renamed = 0;
            for (int i = 0; i < nameCount; i++)
            {
                int slen = BitConverter.ToInt32(jpnUncomp, np);
                np += 4;
                string s = Encoding.ASCII.GetString(jpnUncomp, np, slen - 1);
                if (s == "ui_c_inGameFonts_jpn")
                {
                    byte[] rep = Encoding.ASCII.GetBytes("ui_c_inGameFonts_kor");
                    Array.Copy(rep, 0, jpnUncomp, np, rep.Length);
                    renamed++;
                }
                else if (s == "ui_c_inGameFonts_jpn_F0")
                {
                    byte[] rep = Encoding.ASCII.GetBytes("ui_c_inGameFonts_kor_F0");
                    Array.Copy(rep, 0, jpnUncomp, np, rep.Length);
                    renamed++;
                }
                np += slen + 8;
            }
            if (renamed != 2)
                throw new InvalidDataException("Expected to rename 2 JPN font names, renamed " + renamed);

            // 2. Locate all 4 export entries (68 bytes each in ui_c_inGameFonts_jpn.xxx)
            int[] expStarts = new int[4];
            int ep = expOff;
            for (int i = 0; i < 4; i++)
            {
                expStarts[i] = ep;
                int genCnt = BitConverter.ToInt32(jpnUncomp, ep + 52);
                ep += 68 + genCnt * 4;
            }

            // Read original Export offsets/sizes
            int swfOff = BitConverter.ToInt32(jpnUncomp, expStarts[1] + 40);     // 0x87C
            int swfSz  = BitConverter.ToInt32(jpnUncomp, expStarts[1] + 36);     // 0x4320
            int texOff = BitConverter.ToInt32(jpnUncomp, expStarts[2] + 40);     // 0x4B9C
            int refOff = BitConverter.ToInt32(jpnUncomp, expStarts[3] + 40);     // 0x104CC8
            int refSz  = BitConverter.ToInt32(jpnUncomp, expStarts[3] + 36);     // 0x2C

            // 3. Build new Export[1] (SwfMovie): 28-byte header + gfxBlob + 8-byte None trailer
            // Original SwfMovie: 28 bytes prefix (RawData Property + TArray count), GFX @ +28, 8 bytes trailer
            byte[] swfPrefix = new byte[28];
            Array.Copy(jpnUncomp, swfOff, swfPrefix, 0, 28);
            // Patch RawData ArrayProperty Size (+16 = gfxBlob.Length + 4) and TArray Count (+24 = gfxBlob.Length)
            Array.Copy(BitConverter.GetBytes(gfxBlob.Length + 4), 0, swfPrefix, 16, 4);
            Array.Copy(BitConverter.GetBytes(gfxBlob.Length), 0, swfPrefix, 24, 4);

            byte[] swfTrailer = new byte[8];
            Array.Copy(jpnUncomp, swfOff + swfSz - 8, swfTrailer, 0, 8);

            int newSwfSz = 28 + gfxBlob.Length + 8;
            int newTexOff = swfOff + newSwfSz;

            // 4. Build new Export[2] (Texture2D ui_c_inGameFonts_kor_F0): 0x11C header + dxt5Pixels + 16-byte tail
            byte[] texHeader = new byte[0x11C];
            Array.Copy(jpnUncomp, texOff, texHeader, 0, 0x11C);
            // Patch SizeX (+0x18) and SizeY (+0x34)
            Array.Copy(BitConverter.GetBytes(texW), 0, texHeader, 0x18, 4);
            Array.Copy(BitConverter.GetBytes(texH), 0, texHeader, 0x34, 4);
            // Recalculate ALL THREE FByteBulkData absolute UPK file offsets cleanly!
            Array.Copy(BitConverter.GetBytes(newTexOff + 0xEC),  0, texHeader, 0xE8,  4); // SourceArt BulkData OffInFile
            Array.Copy(BitConverter.GetBytes(newTexOff + 0xFC),  0, texHeader, 0xF8,  4); // Second empty BulkData OffInFile
            Array.Copy(BitConverter.GetBytes(dxt5Pixels.Length), 0, texHeader, 0x110, 4); // Mip[0] ElementCount
            Array.Copy(BitConverter.GetBytes(dxt5Pixels.Length), 0, texHeader, 0x114, 4); // Mip[0] SizeOnDisk
            Array.Copy(BitConverter.GetBytes(newTexOff + 0x11C), 0, texHeader, 0x118, 4); // Mip[0] OffInFile (exact pixel start!)

            byte[] texTail = new byte[16];
            Array.Copy(BitConverter.GetBytes(texW), 0, texTail, 0, 4);
            Array.Copy(BitConverter.GetBytes(texH), 0, texTail, 4, 4);
            // bytes 8..15 = 0

            int newTexSz = 0x11C + dxt5Pixels.Length + 16;
            int newRefOff = newTexOff + newTexSz;
            int totalPkgSize = newRefOff + refSz;

            // 5. Assemble final UPK
            byte[] outPkg = new byte[totalPkgSize];
            // Copy UPK header + Name/Import/Export tables + Export[0] (everything up to swfOff)
            Array.Copy(jpnUncomp, 0, outPkg, 0, swfOff);
            // Write Export[1] SwfMovie
            Array.Copy(swfPrefix, 0, outPkg, swfOff, 28);
            Array.Copy(gfxBlob, 0, outPkg, swfOff + 28, gfxBlob.Length);
            Array.Copy(swfTrailer, 0, outPkg, swfOff + 28 + gfxBlob.Length, 8);
            // Write Export[2] Texture2D
            Array.Copy(texHeader, 0, outPkg, newTexOff, 0x11C);
            Array.Copy(dxt5Pixels, 0, outPkg, newTexOff + 0x11C, dxt5Pixels.Length);
            Array.Copy(texTail, 0, outPkg, newTexOff + 0x11C + dxt5Pixels.Length, 16);
            // Write Export[3] CombinedReferencer
            Array.Copy(jpnUncomp, refOff, outPkg, newRefOff, refSz);

            // 6. Patch ExportTable SerialSize (+36) and SerialOffset (+40) for Exports 1, 2, 3
            Array.Copy(BitConverter.GetBytes(newSwfSz),  0, outPkg, expStarts[1] + 36, 4);
            Array.Copy(BitConverter.GetBytes(swfOff),    0, outPkg, expStarts[1] + 40, 4);
            Array.Copy(BitConverter.GetBytes(newTexSz),  0, outPkg, expStarts[2] + 36, 4);
            Array.Copy(BitConverter.GetBytes(newTexOff), 0, outPkg, expStarts[2] + 40, 4);
            Array.Copy(BitConverter.GetBytes(refSz),     0, outPkg, expStarts[3] + 36, 4);
            Array.Copy(BitConverter.GetBytes(newRefOff), 0, outPkg, expStarts[3] + 40, 4);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outKorXxxPath)));
            File.WriteAllBytes(outKorXxxPath, outPkg);
        }

        // =========================================================================
        // 4. DefineFont3 Glyph Extractor & Localization QA Validator
        // =========================================================================

        public static HashSet<char> ExtractGfxGlyphs(byte[] gfx)
        {
            var glyphs = new HashSet<char>();
            if (gfx.Length < 12 || gfx[0] != 'G' || gfx[1] != 'F' || gfx[2] != 'X')
                throw new InvalidDataException("Not a valid GFX SWF blob");

            int sz = BitConverter.ToInt32(gfx, 4);
            int p = 8;
            int nbits = (gfx[p] >> 3) & 0x1F;
            p += (5 + 4 * nbits + 7) / 8 + 4; // skip RECT + FPS + FrameCount
            int end = Math.Min(gfx.Length, sz);

            while (p + 2 <= end)
            {
                ushort tc = BitConverter.ToUInt16(gfx, p);
                p += 2;
                int tagType = tc >> 6;
                int tagLen = tc & 0x3F;
                if (tagLen == 0x3F)
                {
                    if (p + 4 > end) break;
                    tagLen = BitConverter.ToInt32(gfx, p);
                    p += 4;
                }
                if (tagType == 75) // DefineFont3
                {
                    int q = p + 2; // skip fontId
                    byte flags = gfx[q++];
                    q++; // lang
                    byte nameLen = gfx[q++];
                    q += nameLen;
                    ushort numGlyphs = BitConverter.ToUInt16(gfx, q);
                    q += 2;
                    bool wideOffsets = (flags & 0x08) != 0;
                    bool wideCodes = (flags & 0x04) != 0;
                    bool isStrippedFont = (!wideOffsets && numGlyphs > 1
                        && BitConverter.ToUInt16(gfx, q) == 0
                        && BitConverter.ToUInt16(gfx, q + 2) == 4);
                    int ct;
                    if (isStrippedFont)
                    {
                        // GFx stripped DefineFont3: 4-byte dummy offset header (00 00 04 00) followed immediately by CodeTable
                        ct = q + 4;
                    }
                    else
                    {
                        uint codeTableOff = wideOffsets
                            ? BitConverter.ToUInt32(gfx, q + numGlyphs * 4)
                            : BitConverter.ToUInt16(gfx, q + numGlyphs * 2);
                        ct = q + (int)codeTableOff;
                    }
                    for (int i = 0; i < numGlyphs; i++)
                    {
                        char c = wideCodes ? (char)BitConverter.ToUInt16(gfx, ct + i * 2) : (char)gfx[ct + i];
                        glyphs.Add(c);
                    }
                }
                p += tagLen;
                if (tagType == 0) break;
            }
            return glyphs;
        }

        public static Dictionary<string, Dictionary<string, string>> ParseIniSections(string text)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string curSec = "";
            foreach (string rawLine in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
            {
                string t = rawLine.Trim();
                if (t.Length == 0 || t.StartsWith(";")) continue;
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    curSec = t.Substring(1, t.Length - 2);
                    if (!result.ContainsKey(curSec))
                        result[curSec] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    continue;
                }
                int eq = rawLine.IndexOf('=');
                if (eq > 0)
                {
                    if (!result.ContainsKey(curSec))
                        result[curSec] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    string k = rawLine.Substring(0, eq).Trim();
                    string v = rawLine.Substring(eq + 1);
                    result[curSec][k] = v;
                }
            }
            return result;
        }

        private static readonly Regex TagRegex = new Regex(@"(\[[A-Za-z0-9_+,]+\]|%[0-9.]*[sdifuxSDIFUX])", RegexOptions.Compiled);

        private static Dictionary<string, int> ExtractTags(string s)
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in TagRegex.Matches(s))
            {
                string val = m.Value;
                if (!map.ContainsKey(val)) map[val] = 0;
                map[val]++;
            }
            return map;
        }

        public static List<ValidationIssue> ValidatePair(string fileName, string engText, string korText, HashSet<char> fontGlyphs)
        {
            var issues = new List<ValidationIssue>();
            var engSecs = ParseIniSections(engText);
            var korSecs = ParseIniSections(korText);

            var missingGlyphCounts = new Dictionary<char, int>();
            var missingGlyphSample = new Dictionary<char, string>();

            foreach (var secKv in korSecs)
            {
                string sec = secKv.Key;
                foreach (var kv in secKv.Value)
                {
                    string k = kv.Key;
                    string v = kv.Value;

                    // 1. Check CP949 mojibake / replacement char
                    if (v.IndexOf('\uFFFD') >= 0 || v.IndexOf('\uBB69') >= 0)
                    {
                        issues.Add(new ValidationIssue
                        {
                            Severity = "ERROR",
                            File = fileName,
                            Section = sec,
                            Key = k,
                            Message = "Possible encoding corruption (mojibake/U+FFFD/U+BB69) in value: " + (v.Length > 60 ? v.Substring(0, 60) + "..." : v)
                        });
                    }

                    // 2. Check missing font glyphs (skip unused Xbox 360 [Chatpad] symbol table)
                    if (fontGlyphs != null && !sec.Equals("Chatpad", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (char c in v)
                        {
                            if (c < 32) continue;
                            if (!fontGlyphs.Contains(c))
                            {
                                if (!missingGlyphCounts.ContainsKey(c))
                                {
                                    missingGlyphCounts[c] = 0;
                                    missingGlyphSample[c] = "[" + sec + "] " + k;
                                }
                                missingGlyphCounts[c]++;
                            }
                        }
                    }

                    // 3. Check tag / placeholder parity against English source
                    if (engSecs.ContainsKey(sec) && engSecs[sec].ContainsKey(k))
                    {
                        var eTags = ExtractTags(engSecs[sec][k]);
                        var kTags = ExtractTags(v);
                        foreach (var et in eTags)
                        {
                            int kc = kTags.ContainsKey(et.Key) ? kTags[et.Key] : 0;
                            if (kc != et.Value)
                            {
                                issues.Add(new ValidationIssue
                                {
                                    Severity = "WARN",
                                    File = fileName,
                                    Section = sec,
                                    Key = k,
                                    Message = string.Format("Tag mismatch for {0}: EN={1}, KO={2}", et.Key, et.Value, kc)
                                });
                            }
                        }
                    }
                }
            }

            foreach (var mg in missingGlyphCounts)
            {
                issues.Add(new ValidationIssue
                {
                    Severity = "ERROR",
                    File = fileName,
                    Section = "-",
                    Key = missingGlyphSample[mg.Key],
                    Message = string.Format("Missing font glyph U+{0:X4} '{1}' (used {2} times)", (int)mg.Key, mg.Key, mg.Value)
                });
            }

            return issues;
        }

        // =========================================================================
        // 6. Dynamic Patching Helpers (Zero-Original-Bytes Runtime Assembly)
        // =========================================================================

        private static readonly Regex PureBtnRx = new Regex(@"^""?(\[[^\]]+\]|\s|\+|,|/|->)+""?$", RegexOptions.Compiled);
        private static readonly Regex TimingRx = new Regex(@"^(\d+,\d+,)", RegexOptions.Compiled);

        /// <summary>
        /// Applies a Section -> Key -> KoreanValue override dictionary onto an English INI template string.
        /// Preserves comments, blank lines, ordering, subtitle frame timing prefixes, quoting, and pure button prompts.
        /// </summary>
        public static string ApplyIniOverridesToString(
            string engContent,
            Dictionary<string, Dictionary<string, string>> overrides,
            out int appliedCount)
        {
            string[] engLines = (engContent ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            // Drop trailing empty split element if original ended with newline
            int lineCount = engLines.Length;
            if (lineCount > 0 && engLines[lineCount - 1].Length == 0) lineCount--;

            var outLines = new List<string>(lineCount);
            string curSec = "";
            appliedCount = 0;

            for (int i = 0; i < lineCount; i++)
            {
                string line = engLines[i];
                string t = line.Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    curSec = t.Substring(1, t.Length - 2);
                    outLines.Add(line);
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq > 0 && !t.StartsWith(";"))
                {
                    string key = line.Substring(0, eq).Trim();
                    string engVal = line.Substring(eq + 1);
                    bool engQuoted = (engVal.Length >= 2 && engVal[0] == '"' && engVal[engVal.Length - 1] == '"');
                    bool isPureBtn = PureBtnRx.IsMatch(engVal);

                    Dictionary<string, string> secDict;
                    string ovVal;
                    if (!isPureBtn && overrides != null &&
                        overrides.TryGetValue(curSec, out secDict) &&
                        secDict.TryGetValue(key, out ovVal))
                    {
                        string val = ovVal ?? "";
                        string engUnq = engQuoted ? engVal.Substring(1, engVal.Length - 2) : engVal;
                        Match tm = TimingRx.Match(engUnq);
                        if (tm.Success && !Regex.IsMatch(val, @"^""?\d+,\d+,"))
                        {
                            string prefix = tm.Groups[1].Value;
                            if (val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"')
                                val = "\"" + prefix + val.Substring(1);
                            else
                                val = prefix + val;
                        }
                        if (engQuoted && !(val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"'))
                            val = "\"" + val + "\"";
                        else if (!engQuoted && (val.StartsWith(" ") || val.EndsWith(" ")) &&
                                 !(val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"'))
                            val = "\"" + val + "\"";

                        outLines.Add(key + "=" + val);
                        appliedCount++;
                    }
                    else
                    {
                        outLines.Add(line);
                    }
                }
                else
                {
                    outLines.Add(line);
                }
            }

            return string.Join("\r\n", outLines.ToArray()) + "\r\n";
        }

        /// <summary>
        /// Idempotently appends [GFxFonts.kor] and [GFxFontLib.kor] right after [GFxFontLib.jpn]
        /// in vanilla PCG-DCFEngine.ini without modifying English or Japanese font configs.
        /// </summary>
        public static string PatchEngineIniForKor(string engineIni)
        {
            if (engineIni.IndexOf("[GFxFonts.kor]", StringComparison.OrdinalIgnoreCase) >= 0 &&
                engineIni.IndexOf("[GFxFontLib.kor]", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return engineIni;
            }

            string korBlock =
                "\r\n[GFxFonts.kor]\r\n" +
                "HUDText=Injustice\r\n" +
                "SmallText=Injustice\r\n" +
                "MainText=Injustice\r\n" +
                "TimerText=Injustice\r\n" +
                "TitleText=Injustice\r\n" +
                "\r\n[GFxFontLib.kor]\r\n" +
                "FontLib=ui_c_inGameFonts_kor.gfx\r\n";

            int jpnIdx = engineIni.IndexOf("FontLib=ui_c_inGameFonts_jpn.gfx", StringComparison.OrdinalIgnoreCase);
            if (jpnIdx >= 0)
            {
                int lineEnd = engineIni.IndexOf('\n', jpnIdx);
                if (lineEnd >= 0)
                    return engineIni.Insert(lineEnd + 1, korBlock);
            }

            return engineIni.TrimEnd('\r', '\n') + "\r\n" + korBlock;
        }
    }
}
