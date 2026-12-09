# 마을 경제 연결 — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-12-09 (Q1~Q4 권장안 2026-12-08 승인, ①~④ 사람 점검 2026-12-09 완료)
> 대화 모드로 단계별 진행(①→④)했다. 구현 커밋은 §10.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

## 1. 목적
지금까지 보기만 하던 3D 마을에 M3의 `VillageModel`과 원장을 연결해서, 마을에서 자원을 모으고(수령) 건물을 짓고 올리며, 그 자원으로 에디터에서 던전을 저장하는 기본 순환을 처음으로 실제 게임에서 돌게 한다. 상태는 껐다 켜도 남는다.

## 2. 범위
- **포함**
  - Core: `VillageModel`의 미수령 생산 조회(부수 효과 없음), 상태 스냅샷과 복원, 마을 저장 파일 읽기/쓰기와 검증
  - Unity 마을: 자원 표시줄(Wood/Stone/Gold), 미수령 생산 표시와 `수령` 버튼, 건물 패널(레벨, 시간당 생산, 다음 비용, `건설`/`업그레이드` 버튼), 이름표에 레벨 표시, 미건설(레벨 0) 외형
  - 마을 저장: `persistentDataPath/village/village.json`, 바뀔 때마다 저장
  - 에디터: 샌드박스 원장을 마을 원장으로 교체(던전 저장 비용이 마을 자원에서 나간다), 상태 줄에 자원 표시
  - 개발용 보조(§4.6): 에디터(Unity Editor)에서만 보이는 시간 건너뛰기
- **범위 밖**
  - 던전 운영(유지비 1시간 정산, Gold 수입, 휴면/재개). Core `DungeonOperation`은 있지만 "어느 던전이 운영 중인가"의 정의와 UI가 없다. 별도 명세(§8 Q1)
  - 레벨 구간별 다른 모델(레벨 1~10을 몇 단계 외형으로 나누는 것). 아트를 고른 뒤 후속(§8 Q3)
  - 3D 건물 클릭으로 패널 열기, 생산 애니메이션, 자원 더미 크기 변화, 효과음
  - `ECONOMY.md` 수치와 허용 범위 변경, 경제 시뮬레이터 변경
  - 클라우드 저장, 저장 조작 방지(M7)

## 3. 기준 문서
- `docs/design/GDD.md` §3(마을 루프), §6(마을 v0)
- `docs/design/ECONOMY.md` §2(레벨 표, 오프라인 상한 24시간, 시작 자원 Wood 50), §4(불변식 1, 2, 3, 5)
- `docs/decisions.md` 2026-11-21(M5 샌드박스 원장: "마을 연결은 원장 교체로 끝난다"), 2026-11-13(JSON은 Newtonsoft, 저장은 자동 바인딩)
- `docs/specs/_archive/village-3d.md`, `docs/specs/_archive/village-terrain.md`(마을 화면), `docs/specs/_archive/m5-editor.md` §4.4, §7(저장 게이트, 샌드박스)

## 4. 규칙과 모델

### 4.1 Core: `VillageModel` 추가 API (`Core/Village`)
- `Resources PendingProduction()`: 지금 `Collect()`하면 들어올 양. 상태와 원장을 바꾸지 않는다. `Collect()`와 같은 계산(오프라인 상한, carry)을 한 메서드에서 공유해 둘이 어긋나지 않게 한다.
- `VillageSnapshot Snapshot()`: `Levels[2]`, `Carry[2]`, `LastCollectUtc`.
- `static VillageModel Restore(ILedger ledger, IClock clock, VillageSnapshot snapshot)`: 스냅샷으로 만든다. 값 검사(§4.2)를 통과한 스냅샷만 받는다(아니면 `ArgumentException`).
- 기존 `Collect`/`TryLevelUp`의 동작과 기존 시험 기대값은 바꾸지 않는다.

### 4.2 Core: 마을 저장 파일 (`Core/Village/VillageSave.cs`)
```json
{ "schemaVersion": 1,
  "balances": { "wood": 50, "stone": 0, "gold": 0 },
  "buildings": { "lumberYard": { "level": 0, "carry": 0 }, "quarry": { "level": 0, "carry": 0 } },
  "lastCollectUtc": "2026-12-08T00:00:00Z" }
```
- `VillageSave.Write(Resources balances, VillageSnapshot s) → string`, `VillageSave.TryRead(string json, out Resources balances, out VillageSnapshot s) → VillageSaveError`.
- 자동 바인딩(Newtonsoft, `DateParseHandling.None`, 날짜는 ISO 8601 UTC 문자열을 직접 파싱). 로컬 파일이라도 손상과 손 편집을 가정하고 검사한다.
- 오류 코드 `VillageSaveError`: `None`, `Malformed`(JSON 아님, 필드 누락/형 불일치), `UnsupportedVersion`(1이 아님), `OutOfRange`(레벨 0~`MaxBuildingLevel` 밖, carry 0~3599 밖, 잔액 음수), `BadTime`(UTC로 읽을 수 없음).
- 모르는 필드는 무시한다(던전 파일과 달리 신뢰 경계 밖에서 오지 않는다) [임시].
- 미래 시각의 `lastCollectUtc`는 오류가 아니다. 기존 규칙(시계가 거꾸로 가면 생산 0)대로 시계가 따라잡을 때까지 생산이 없다.

### 4.3 원장 복원
- 저장된 잔액으로 `new Ledger(clock, balances)`를 만든다. 거래 기록은 저장하지 않는다(세션마다 초기 잔액 = 읽은 잔액이라 보존 점검은 세션 안에서 성립).
- 저장 파일이 없으면 새 마을: `EconomyTable.StartBalances`, 건물 레벨 0, `lastCollectUtc` = 지금.

### 4.4 Unity: 저장소와 공유 (`Unity/Village/`)
- `VillageStore`: 파일 읽기/쓰기만 맡는다(임시 파일에 쓴 뒤 교체, 입출력 오류는 예외 대신 false). 경로는 생성자로 받고 `CreateDefault()`가 `persistentDataPath/village`.
- `VillageGame`(이름 [임시]): `ILedger` + `VillageModel` + `VillageStore`를 묶고 `Load()`, `Save()`, `Collect()`, `TryLevelUp(type)`을 제공한다. 상태가 바뀌는 동작 뒤에 바로 `Save()`한다. 씬마다 새로 `Load()`한다(씬 사이 정적 상태를 두지 않는다. 한 번에 한 씬만 열린다).
- 읽기 실패(`VillageSaveError != None`): 원본을 `village.bad-<UTC yyyyMMddHHmmss>.json`으로 옮기고 새 마을로 시작하며, 마을 배너로 알린다 [임시]. 원본을 덮어쓰지 않는다.
- 시계는 `IClock` 주입(실행은 `UnityClock`, 시험은 `ManualClock`).

### 4.5 Unity: 마을 화면
- 위쪽 자원 표시줄: `Wood 123  Stone 45  Gold 0`(아이콘 아트가 생기기 전까지 글자). 문구 키는 `UiTextEn`/`UiTextKo`.
- 미수령 표시와 `수령` 버튼: `+W 37 / +S 12`. 미수령이 0이면 버튼 비활성. 미수령 값은 0.5초마다 갱신(매 프레임 문자열 만들지 않음) [임시].
- 건물 패널(화면 오른쪽 고정 [임시]): 건물마다 한 줄 — 이름, `Lv n`, `+n/h`, 다음 비용, 버튼. 버튼 문구는 레벨 0이면 `건설`, 그 밖은 `업그레이드`, 최대 레벨이면 `최대`(비활성). 비용이 부족하면 비활성이고, 부족한 자원과 미수령을 받으면 살 수 있는지는 표시하지 않는다(단순화).
  - `TryLevelUp`은 Core 규칙대로 먼저 Collect한다. 그래서 "미수령을 받으면 살 수 있는" 경우 버튼을 활성으로 둔다: 활성 판정 = `잔액 + 미수령`이 다음 비용을 덮는가.
- 이름표: 건물 이름표(`벌목장`)는 그대로 두고 그 아래에 레벨 표시(`Lv 3`, 레벨 0이면 `미건설`)를 따로 단다. 레벨이 바뀌면 레벨 표시만 바꾼다(2026-12-08 구현 때 변경: 한 줄로 합치면 기존 이름표 시험 기대값을 바꿔야 해서).
- 미건설 외형: 레벨 0인 건물은 모델을 숨기고 그 자리에 `village.plot`(빈 터) 플레이스홀더를 둔다. 아트가 정해지면 `ArtCatalogBuilder` 표만 바꾼다(§8 Q3). 레벨 1 이상은 지금 모델 그대로.
- 기존 버튼(`던전 만들기`, `가져온 던전`, 언어)과 공유 기능은 그대로 둔다.

### 4.6 Unity: 에디터 원장 교체
- `EditorBootstrap.Initialize()`(실행 경로)는 `VillageGame.Load()`의 원장을 쓴다. 던전 저장이 성공하면 `VillageGame.Save()`.
- 시험 경로(`Initialize(..., startingBalance, ...)`)는 그대로 둔다(기존 시험 수정 없음).
- 상태 줄의 `SANDBOX` 대신 자원 표시. `EditorSandbox`는 시험용 시작값으로만 남긴다(§8 Q2). 시험 경로(샌드박스)로 시작하면 지금처럼 `SANDBOX`를 보인다.
- 에디터에서 마을로 돌아오면 마을은 파일에서 다시 읽으므로 차감이 바로 보인다.
- 던전 저장은 됐는데 마을 파일 쓰기만 실패하면 메시지로 알린다(차감을 되돌리지 않는다. 다음 실행에서 그 차감이 사라질 수 있다) [임시]. 마을 파일을 읽지 못해 저장이 꺼졌거나 손상 파일을 옮겼으면 에디터 시작 메시지로도 알린다.

### 4.7 개발용 시간 건너뛰기 (§8 Q4)
- `#if UNITY_EDITOR`에서만 마을 화면에 `+1h`, `+8h` 버튼. `UnityClock` 대신 `OffsetClock`(실제 시각 + 오프셋)을 쓰고 오프셋은 `PlayerPrefs` 키 `dbv.debug.clockOffsetMinutes`에 저장해 씬과 재시작을 넘어 일관되게 유지한다. 원장에 직접 입금하는 치트는 두지 않는다.
- 빌드(플레이어)에는 버튼도 오프셋도 없다.
- 오프셋은 앞으로만 간다(되돌리는 버튼 없음: 되돌리면 마지막 수령 시각이 미래가 되어 생산이 멈춘다). 처음부터 다시 하려면 `village.json`과 PlayerPrefs 키를 지운다. 버튼은 왼쪽 위 `가져온 던전` 아래, 결과는 상태 줄에 `[개발]` 표시로 남긴다. 에디터 씬도 같은 `DebugClock.Create()`를 써서 두 씬의 시각이 같다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 통과(기존 837 + 새 시험) | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 850개 이상 |
| 2 | 저장 왕복: `Write` → `TryRead` → `Restore` 후 `Snapshot`과 잔액이 같다 | 1과 같음(`VillageSaveTests`) | 통과 |
| 3 | `PendingProduction()` 뒤 `Collect()`가 같은 값을 돌려주고, `PendingProduction()`은 원장 거래 수를 바꾸지 않는다 | 1과 같음 | 통과 |
| 4 | §6의 잘못된 저장 파일이 모두 지정한 오류 코드로 거부된다 | 1과 같음 | 통과 |
| 5 | 분할 수령 결정성: 저장/복원을 사이에 끼운 수령 총량 = 한 번에 수령한 총량(상한 이내) | 1과 같음 | 통과 |
| 6 | Unity EditMode 통과(기존 1044 + 새 시험) | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 |
| 7 | Unity PlayMode 통과: 마을 화면 시나리오(건설 → 시간 경과 → 수령 → 업그레이드 → 재시작 후 상태 유지), 에디터 저장 차감이 마을 파일에 반영 | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0, 결과 파일이 방금 수정됨 |
| 8 | Core 순수성: `Core/`에 `UnityEngine`, `DateTime.Now/UtcNow`, `System.Random` 없음 | 기존 순수성 점검(마일스톤 명세 패턴) | 0건 |
| 9 | Village가 Dungeon을 참조하지 않음 | `Get-ChildItem Assets/Scripts/Core/Village -Recurse -Filter *.cs \| Select-String 'DBV.Core.Dungeon'` | 0건 |
| 10 | 새 화면 문구가 리터럴이 아님 | `UiLiteralTests`(EditMode) | 통과 |
| 11 | 사람 점검: 마을에서 건설·수령·업그레이드, 에디터 저장 후 마을 자원 감소, 재시작 후 유지 | 수동 | 사람이 확인 |

## 6. 검증 데이터
- **잘못된 저장 파일**(Core 시험에 문자열로 둔다): 빈 문자열 → `Malformed`, `[]` → `Malformed`, `schemaVersion` 2 → `UnsupportedVersion`, 레벨 11 → `OutOfRange`, 레벨 -1 → `OutOfRange`, carry 3600 → `OutOfRange`, wood -1 → `OutOfRange`, `lastCollectUtc` "어제" → `BadTime`, `buildings` 누락 → `Malformed`.
- **골든 저장 문자열**: 새 마을(시각 `EconomyTable.SimulationStartUtc`)의 `Write` 출력 1개를 시험에 고정(줄바꿈 `\n` 정규화).
- **불변식**: ECONOMY §4 1(음수 없음), 2(세션 안 보존: `Ledger.VerifyConservation`), 3(결정성), 5(상한, 역행 시계 0)를 저장/복원을 낀 경로로 다시 확인한다.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 저장 경로 | `persistentDataPath/village/village.json` | `VillageStore.CreateDefault` |
| 손상 파일 처리 | `.bad-<시각>.json`으로 옮기고 새 마을 | `VillageGame.Load` |
| 모르는 필드 | 무시 | `VillageSave.TryRead` |
| 미수령 갱신 주기 | 0.5초 | 마을 HUD 상수 |
| 건물 패널 위치 | 화면 오른쪽 고정 | `UiTheme` |
| 미건설 외형 | `village.plot` 플레이스홀더 | `ArtManifest`/`ArtCatalogBuilder` |
| 시간 건너뛰기 단위 | +1h, +8h | 마을 디버그 상수 |

## 8. Open Questions
> 2026-12-08 사람이 권장안으로 결정했다. 남은 항목 없음.
- [x] Q1. 던전 운영(유지비/Gold 수입/휴면)은 이 명세 밖으로 둔다(운영 중 던전의 정의, 여러 던전의 정산, 휴면 UI가 별도 설계). Gold는 계속 0이다.
- [x] Q2. 에디터 샌드박스는 실행 경로에서 없애고 §4.7 시간 건너뛰기로 대신한다. `EditorSandbox`는 시험용 시작값으로만 남는다.
- [x] Q3. 미건설 외형은 납작한 상자 플레이스홀더(`village.plot`)로 시작한다. 아트는 나중에 `ArtCatalogBuilder` 표만 바꾼다.
- [x] Q4. 시간 건너뛰기는 §4.7(Unity Editor 전용 시계 오프셋)로 한다. 디버그 입금 버튼은 두지 않는다.

## 9. 제약
- Core는 UnityEngine 참조 금지, `IClock` 주입, 새 패키지 금지(Newtonsoft는 이미 있음).
- `Core/Village`는 `Core/Dungeon`을 참조하지 않는다. 에디터는 `ILedger`만 받는다(저장 게이트 변경 없음).
- `EconomyTable` 수치와 허용 범위는 바꾸지 않는다. 기존 시험 기대값을 바꾸지 않는다.
- 새 화면 문구는 `UiText` 키, 색·크기는 `UiTheme`, 시각 오브젝트는 `ArtManifest.Create`.
- 씬/프리팹 YAML을 텍스트로 고치지 않는다(마을 씬은 `VillageBootstrap`이 런타임에 만든다).

## 10. 단계와 구현 상태
| 단계 | 내용 | 점검 |
|---|---|---|
| ① | Core: `PendingProduction`, `Snapshot`/`Restore`, `VillageSave` + 시험 | 조건 1~5, 8, 9 |
| ② | Unity: `VillageStore`/`VillageGame`, 마을 HUD(자원, 수령, 건물 패널), 이름표 레벨, 미건설 외형 | 조건 6, 7(마을), 10, 사람 점검 |
| ③ | 에디터 원장 교체, 상태 줄 자원 표시 | 조건 6, 7(에디터), 사람 점검 |
| ④ | 개발용 시간 건너뛰기(Q4 결정에 따라) | 사람 점검 |

- 구현 커밋: ① `7b9187a`(Core), ② `d21bf3d`(마을 화면), ③ `0cbdd24`(에디터 원장 교체), ④ `eb6269d`(시간 건너뛰기). 문서 커밋은 `002f776`, `9190164`, `c77f8ee`, `e04889b`.
