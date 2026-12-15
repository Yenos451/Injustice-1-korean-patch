# Injustice: Gods Among Us Ultimate Edition — 현대화 한글 패치 (PC / Steam)

*Injustice: Gods Among Us Ultimate Edition* (PC / Steam)을 위한 **동적(Zero-Original-Bytes) 현대화 한글 패치**, **단독 실행 GUI 패처**, **번역 비교·수정 에디터**, 그리고 **Font v2 GPU 텍스처 아틀라스 빌드 도구** 프로젝트입니다.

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

1. GitHub Releases에서 **`InjusticeKorPatcher.exe`**를 내려받아 실행합니다. *(Windows 기본 `.NET Framework 4.x` 사용, 별도 런타임 불필요)*
2. Steam 게임 폴더가 자동 감지되면 **`한글 패치 설치 / 업데이트`** 버튼을 클릭합니다.
3. Steam 라이브러리 → *Injustice: Gods Among Us Ultimate Edition* 우클릭 → **속성** → **일반** → **시작 옵션**에 아래 문구를 입력합니다.
   ```text
   -LANGUAGEFORCOOKING=kor
   ```
4. 게임을 실행합니다.
   > **참고:** 온라인 멀티플레이 매칭 시에는 패처에서 **`영문 순정으로 복원`** 버튼을 누르고 시작 옵션을 잠시 비운 뒤 플레이하세요.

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
