# 인저스티스: 갓 어몽 어스 재번역 용어집 (초안)

재번역 시 고유명사·시스템 용어·기술명을 통일하기 위한 기준표입니다.  
확정된 용어를 아래에 채운 뒤 섹션별 재번역을 진행합니다.

## 1. 주요 캐릭터 (본편 + DLC)

| 영문 원문 | 권장 한글 표기 | 비고 |
| :--- | :--- | :--- |
| Superman / Clark Kent | 슈퍼맨 / 클라크 켄트 | |
| Batman / Bruce Wayne | 배트맨 / 브루스 웨인 | |
| Wonder Woman / Diana | 원더우먼 / 다이애나 | |
| The Flash / Barry Allen | 플래시 / 배리 앨런 | |
| Green Lantern / Hal Jordan | 그린 랜턴 / 할 조던 | |
| Aquaman / Arthur Curry | 아쿠아맨 / 아서 커리 | |
| Cyborg / Victor Stone | 사이보그 / 빅터 스톤 | |
| Nightwing / Dick Grayson | 나이트윙 / 딕 그레이슨 | |
| Green Arrow / Oliver Queen | 그린 애로우 / 올리버 퀸 | |
| Shazam / Billy Batson | 샤잠 / 빌리 뱃슨 | |
| Hawkgirl | 호크걸 | |
| Raven | 레이븐 | |
| The Joker | 조커 | |
| Harley Quinn | 할리 퀸 | |
| Lex Luthor | 렉스 루터 | |
| Catwoman / Selina Kyle | 캣우먼 / 셀리나 카일 | |
| Deathstroke / Slade Wilson | 데스스트로크 / 슬레이드 윌슨 | |
| Bane | 베인 | |
| Sinestro | 시네스트로 | |
| Black Adam | 블랙 아담 | |
| Doomsday | 둠스데이 | |
| Solomon Grundy | 솔로몬 그런디 | |
| Killer Frost | 킬러 프로스트 | |
| Ares | 아레스 | |
| Batgirl (DLC) | 배트걸 | |
| Lobo (DLC) | 로보 | |
| Martian Manhunter (DLC) | 마샨 맨헌터 | |
| Scorpion (DLC) | 스콜피온 | 모탈 컴뱃 게스트 |
| Zatanna (DLC) | 자타나 | |
| General Zod (DLC) | 조드 장군 / 조드 | |

## 2. 세력·지명·세계관

| 영문 원문 | 권장 한글 표기 | 비고 |
| :--- | :--- | :--- |
| Justice League | 저스티스 리그 | |
| Regime | 정권 | 단일 지구 정권(One-Earth Regime) · 코스튬명 통일 |
| Insurgency | 반군 (또는 인서전시) | |
| Metropolis | 메트로폴리스 | |
| Gotham City | 고담 시티 / 고담 | |
| Arkham Asylum | 아캄 수용소 | |
| Watchtower | 워치타워 | |
| Hall of Justice | 정의의 전당 | |
| Fortress of Solitude | 고독의 요새 | |
| S.T.A.R. Labs | S.T.A.R. 연구소 | |
| Stryker's Island | 스트라이커 아일랜드 | |
| Atlantis | 아틀란티스 | |
| Themyscira | 데미스키라 | |
| Phantom Zone | 팬텀 존 | |

## 3. 격투 시스템·UI 용어

| 영문 원문 | 권장 한글 표기 | 비고 |
| :--- | :--- | :--- |
| Meter Burn | 미터 번 (또는 게이지 강화) | 기술표 반복 핵심 용어 |
| Super Move | 슈퍼 무브 (또는 필살기) | |
| Clash | 클래시 (또는 격돌) | |
| Bounce Cancel | 바운스 캔슬 | |
| Character Power / Trait | 캐릭터 특성 / 고유 능력 | |
| Stage Transition | 스테이지 전환 | |
| Interactable | 상호작용 오브젝트 | |
| Combo | 콤보 | |
| Wakeup Attack | 기상 공격 | |
| Chip Damage | 가드 대미지 | |
| Armor | 슈퍼 아머 | |
| Throw / Grab | 잡기 | |
| Anti-Air | 대공 | |
| Projectile | 장풍 / 투사체 | |

## 4. 번역 시 절대 보존해야 하는 엔진 토큰

* **서식 변수:** `%s`, `%d`, `%i`, `\n`
* **입력 아이콘 태그:** `[BP]`, `[FP]`, `[FK]`, `[BK]`, `[R2]`, `[TAG]`, `[Up]`, `[Down]`, `[Away]`, `[Towards]`, `[TowardsDown]`, `[+]`, `[,]`, `[Spacebar]`, `[Backspace]`
* 수정 후 항상 `powershell -ExecutionPolicy Bypass -File .\Tools\Validate.ps1`로 오류 0건 확인
