# 인저스티스 1 한글패치 — Injustice: Gods Among Us Ultimate Edition (PC / Steam)

[![Latest Release](https://img.shields.io/github/v/release/Yenos451/Injustice-1-korean-patch?label=Release&color=e8b94e&style=flat-square)](https://github.com/Yenos451/Injustice-1-korean-patch/releases/latest)
[![Code License: MPL-2.0](https://img.shields.io/badge/Code_License-MPL_2.0-brightgreen?style=flat-square)](https://github.com/Yenos451/Injustice-1-korean-patch/blob/main/LICENSE)
[![Translation License: CC BY-NC-SA 4.0](https://img.shields.io/badge/Translation-CC_BY--NC--SA_4.0-blue?style=flat-square)](https://github.com/Yenos451/Injustice-1-korean-patch/blob/main/Workspace/Translation/LICENSE-TRANSLATION.md)
[![Font License: SIL OFL 1.1](https://img.shields.io/badge/Font_License-SIL_OFL_1.1-lightgrey?style=flat-square)](https://github.com/Yenos451/Injustice-1-korean-patch/blob/main/THIRD_PARTY_LICENSES.md)

**인저스티스: 갓즈 어몽 어스 얼티밋 에디션** (*Injustice: Gods Among Us Ultimate Edition*, PC / 스팀)을 위한 **현대화 한글패치(동적 패치 엔진)**, **단독 실행 GUI 패처**, **번역 비교·수정 에디터**, 그리고 **Font v2 GPU 텍스처 아틀라스 빌드 도구** 프로젝트입니다.

> **👉 [최신 버전 한글패치 다운로드 (GitHub Releases)](https://github.com/Yenos451/Injustice-1-korean-patch/releases/latest)**  
> 일반 사용자분들은 위 링크에서 **`InjusticeKorPatcher.exe`**(약 0.91 MB) 하나만 받아 실행하시면 됩니다.

---

## 주요 특징

1. **원본 게임 파일 0% 내장 — 동적 패치 엔진 (`InjusticeKorPatcher.exe`, ~0.91 MB)**
   - 배포되는 패처 `.exe`와 이 저장소에는 **원본 게임 바이너리, 영문 원문, AES 키 상수, 순정 UE3 패키지가 단 1바이트도 포함되지 않습니다.**
   - 설치 시 사용자 PC에 정품 설치된 Steam 게임 파일(`Injustice.exe`, `Config\Coalesced.ini`, `Localization\Coalesced.eng`, `Asset\ui_c_inGameFonts_jpn.xxx`, DLC `*.eng.eni`)을 읽어 한글 패치 15개 파일을 실시간으로 안전하게 조립합니다.
   - 순정 `Injustice.exe`를 전혀 변조하지 않으며 Steam 시작 옵션(`-LANGUAGEFORCOOKING=kor`)으로 동작하므로 Steam 도전과제에 영향을 주지 않습니다.
   - `Config\Coalesced.ini`는 최초 설치 시 `Coalesced.ini.vanilla_bak`으로 비파괴 백업되며, **영문 순정으로 복원** 버튼 한 번으로 100% 원상 복구할 수 있습니다.

2. **본편 + DLC 12종 전면 재번역 (총 10,000+ 항목)**
   - 스토리 모드·시네마틱 자막, 아케이드 엔딩, UI/메뉴, 기술표·튜토리얼, S.T.A.R. 연구소 미션, 갤러리 프로필, 그리고 DLC 캐릭터 6종(배트걸·로보·마샨 맨헌터·스콜피온·자타나·조드) 및 DLC 미션·코스튬 팩 전체를 전면 재번역했습니다.
   - PC 키보드 및 게임패드(Xbox / PlayStation 컨트롤러) 환경을 모두 고려했습니다.
   - 엔진의 콘솔 이식 특유 `.eni` UTF-16BE 바이트 스왑 동작에 맞춰 모든 DLC `.kor.eni` 파일을 `UTF-16BE (FE FF)`로 정확히 인코딩합니다.

3. **Font v2 GPU 텍스처 아틀라스 현대화 (`Noto Sans KR SemiBold`)**
   - 2014년 구 한글패치의 CPU 벡터 테셀레이션 폰트(`DefineFont3`, 1.85 MB)로 인한 메인 화면 영상 버벅임을 해결하기 위해, 공식 일본어 폰트와 동일한 **Scaleform GFx 4.01 GPU 텍스처 아틀라스(`Tag 1002 FontTextureInfo` + `4096×2048 PF_DXT5`, 2,549자)** 구조로 현대화했습니다.

4. **전용 번역 비교·수정 에디터 (`InjusticeKorEditor.exe`)**
   - 원문과 번역을 나란히 비교하며 검색·카테고리 필터링·실시간 폰트 글리프/태그 검증·자막 프레임 타이밍 자동 잠금·비파괴 오버라이드 저장(`99_User_Overrides.json`)·원클릭 패처 재빌드를 지원합니다.

---

## 설치 및 사용 방법 (일반 사용자)

1. [GitHub Releases 페이지](https://github.com/Yenos451/Injustice-1-korean-patch/releases/latest)에서 **`InjusticeKorPatcher.exe`**를 내려받아 실행합니다. *(Windows 기본 `.NET Framework 4.x` 사용, 별도 런타임 불필요)*
2. Steam 게임 폴더가 자동 감지되면 **`한글 패치 설치 / 업데이트`** 버튼을 클릭합니다.
3. Steam 라이브러리 → *Injustice: Gods Among Us Ultimate Edition* 우클릭 → **속성** → **일반** → **시작 옵션**에 아래 문구를 입력합니다.
   ```text
   -LANGUAGEFORCOOKING=kor
   ```
4. 게임을 실행합니다.
   > **참고:** 온라인 멀티플레이 매칭 시에는 패처에서 **`영문 순정으로 복원`** 버튼을 누르고 시작 옵션을 잠시 비운 뒤 플레이하세요.

---

## 번역 비교·수정 에디터 (`InjusticeKorEditor.exe`)

직접 영문 원문과 한글 번역을 나란히 비교하며 문구를 다듬고, 수정한 내용을 패치와 `.exe`에 바로 반영할 수 있는 전용 GUI 에디터를 제공합니다.

### 주요 기능
- **전체 텍스트 탐색 (10,823건)**: 본편(`9,738건`) + DLC 12종(`1,085건`)을 가상 스크롤 목록으로 지연 없이 탐색할 수 있습니다. *(컨트롤러 입력 커맨드 시퀀스 등 게임 조작에 영향을 주는 키는 자동 보호)*
- **분류·섹션 필터 및 실시간 검색**: UI/메뉴, 스토리·시네마틱 자막, 아케이드 엔딩·갤러리, 기술표·튜토리얼, S.T.A.R. 연구소, DLC 캐릭터 6종, DLC 미션/코스튬 팩, 내가 수정한 항목(`★`), 경고·오류 항목(`⚠`)별로 즉시 필터링합니다.
- **실시간 안전 검증**:
  - **폰트 글리프 검증**: Font v2 아틀라스(`2,549자`)에 없는 문자를 입력하면 즉시 빨간색 오류로 알려줍니다.
  - **서식·버튼 태그 검증**: `%s`, `%d`, `[R2]`, `[FP]` 등 게임 태그가 원문과 어긋나면 즉시 경고를 표시합니다.
  - **자막 타이밍 자동 잠금**: 스토리·엔딩 자막의 프레임 타이밍(`예: 125 ~ 163 프레임`)을 자동으로 분리·잠금해 대사만 안전하게 수정할 수 있습니다.
  - **줄바꿈 자동 변환**: 편집창에서 `Enter`를 누르면 UE3 INI 규격에 맞게 `\n`으로 자동 저장됩니다.
- **비파괴 오버라이드 저장 & 원클릭 재빌드**:
  - 기존 번역 배치 파일은 수정하지 않고, 사용자가 고친 항목만 `Workspace\Translation\Batches\99_User_Overrides.json`(본편)과 `Workspace\Translation\Batches_DLC_User\<DLC명>.json`(DLC)에 별도 저장합니다. 언제든 **`원래 번역으로 되돌리기`**가 가능합니다.
  - 상단 **`저장 & 패치·EXE 재빌드`** 버튼을 누르면 `ApplyOverrides.ps1 -RebuildPatch`와 `BuildPatcherExe.ps1`을 자동 실행해 최신 `InjusticeKorPatcher.exe`를 생성하며, 완료 창에서 바로 패처를 실행해 게임에 적용할 수 있습니다.
  - **`CSV 내보내기`** 버튼으로 현재 필터링된 목록을 Excel용 UTF-8 CSV로 내보낼 수 있습니다.

### 에디터 단축키
| 단축키 | 기능 |
|---|---|
| `Ctrl + F` | 검색창 포커스 |
| `Alt + ↑` / `Alt + ↓` | 이전 / 다음 항목 이동 |
| `F8` | 다음 수정 항목 또는 경고/오류 항목으로 이동 |
| `Ctrl + S` | 사용자 오버라이드 JSON 저장 |
| `Ctrl + Shift + B` | 저장 및 패치·`InjusticeKorPatcher.exe` 재빌드 |

> **참고 (에디터 실행 전 준비):** 에디터는 영문 원문 비교를 위해 로컬 `Workspace\Localization\`에 언팩된 원문 텍스트를 참조합니다. 소스에서 직접 빌드해 에디터를 쓰실 경우, 본인 Steam 게임 파일에서 순정 파일을 `Vanilla_Files\`에 배치한 뒤 `Tools\Unpack.ps1`과 `Tools\ApplyOverrides.ps1`을 한 번 실행해 작업 공간을 준비하세요.

---

## 소스에서 직접 빌드하기 (개발자 / 번역 기여자)

### 사전 요구 사항
- Windows 10 / 11 (`.NET Framework 4.x` 및 Windows PowerShell 5.1 기본 포함)
- 합법적으로 구매·설치된 Steam판 *Injustice: Gods Among Us Ultimate Edition*
- 폰트 아틀라스를 새로 구우려면 시스템에 `Noto Sans KR` 설치 필요 (`Tools\BuildFontV2.ps1`)

### 빌드 명령어
```powershell
# 1. 단독 실행형 동적 패처 EXE 빌드 (Build\InjusticeKorPatcher.exe)
#    (선택: 로컬 Vanilla_Files 폴더가 있으면 자동 엔드투엔드 설치/복원 테스트까지 수행)
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\BuildPatcherExe.ps1

# 2. 전용 번역 비교·수정 에디터 EXE 빌드 (Build\InjusticeKorEditor.exe)
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\BuildEditorExe.ps1

# 3. (선택) Font v2 GPU 아틀라스 재생성
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\BuildFontV2.ps1
```

---

## 폴더 구조

```text
├── Patcher/                   # 단독 동적 패처 GUI & 코어 (C# WinForms) [MPL-2.0]
├── Editor/                    # 번역 비교·수정 에디터 GUI & 코어 (C# WinForms) [MPL-2.0]
├── Tools/                     # 빌드·검증·폰트 아틀라스 생성 스크립트 및 핵심 라이브러리 [MPL-2.0]
├── Workspace/
│   ├── Font/                  # Noto Sans KR 기반 Font v2 아틀라스 (GFX + DXT5 + 메타) [OFL-1.1]
│   └── Translation/
│       ├── Batches/           # 본편 한글 번역 오버라이드 JSON [CC BY-NC-SA 4.0]
│       ├── Batches_DLC/       # DLC 12종 한글 번역 오버라이드 JSON [CC BY-NC-SA 4.0]
│       └── Glossary_template.md
├── LICENSE                    # 코드 라이선스 (Mozilla Public License 2.0)
├── THIRD_PARTY_LICENSES.md    # 서드파티 폰트 라이선스 고지 (Noto Sans KR — SIL OFL 1.1)
└── .gitignore                 # 원본 게임 파일 및 중간 산출물 커밋 차단
```

---

## 라이선스 (License)

이 프로젝트는 구성 요소의 성격에 따라 아래 3가지 라이선스를 적용합니다.

| 대상 | 라이선스 | 비고 |
|---|---|---|
| **소스코드** (`Patcher/`, `Editor/`, `Tools/`) | **Mozilla Public License 2.0 (`MPL-2.0`)** | 기존 파일 수정·재배포 시 수정본 소스 공개 의무 ([전문 보기](https://www.mozilla.org/en-US/MPL/2.0/)) |
| **번역 데이터** (`Workspace/Translation/`) | **CC BY-NC-SA 4.0** | 저작자 표시 · 비영리 · 동일조건변경허락 ([전문 보기](https://creativecommons.org/licenses/by-nc-sa/4.0/)) |
| **폰트 아틀라스** (`Noto Sans KR`) | **SIL Open Font License 1.1 (`OFL-1.1`)** | `THIRD_PARTY_LICENSES.md` 참고 ([전문 보기](https://openfontlicense.org/open-font-license-official-text/)) |

---

## 면책 고지 (Disclaimer)

본 프로젝트는 **비영리 팬 한글화 및 기술 현대화 프로젝트**이며, Warner Bros. Entertainment Inc., DC Comics, NetherRealm Studios와 어떠한 공식적 제휴·후원 관계도 없습니다.  
*Injustice: Gods Among Us* 및 모든 캐릭터·스토리·상표·원본 게임 에셋의 저작권은 각 원저작자에게 있으며, 이 저장소와 배포 파일에는 어떠한 원본 게임 파일이나 상용 에셋도 포함되지 않습니다.
