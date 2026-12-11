# 던전 운영(유지비, Gold 수입, 휴면) — 구현 명세

> 상태: 초안(Q1~Q6 결정됨, 선행 조건 대기) · 마지막 업데이트: 2026-12-11
> 대화 모드로 단계별 진행한다. **선행 조건**: 다중 던전 경제 검증 명세(시뮬레이터 확장, `ECONOMY.md` 허용 범위)가 먼저 끝나야 한다(§2). 그 전에는 코드를 쓰지 않는다.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

## 1. 목적
M3에서 만든 `DungeonOperation`(1시간 단위 유지비 인출, Gold 수입, 휴면)은 경제 시뮬레이터 안에서만 돈다. 이 명세는 그것을 실제 게임의 마을에 연결한다. 저장한 던전이 시간이 지나면 유지비를 내고 Gold를 벌며, 못 내면 휴면에 들어가고, 플레이어가 마을에서 상태를 보고 재개할 수 있게 한다. 이로써 "마을 생산이 던전 건설과 유지를 지탱한다"(GDD 기둥 2)가 처음으로 실제로 닫힌다.

## 2. 범위
- **포함**
  - 던전 개수 한도: 새 던전 저장은 이미 `EconomyTable.MaxDungeons`개이면 거부(`SaveError.TooManyDungeons`). 값은 선행 명세가 정한다
  - Core: `DungeonOperation`의 상태 스냅샷과 복원, 여러 던전의 정산을 묶는 `DungeonOperations`(이름 [임시]), 마을 저장 파일에 운영 상태 추가(`schemaVersion` 2, v1 읽기 호환)
  - 정산 시점: 마을 시작, 수령, 일정 주기, 던전 저장 직전, 재개 직전
  - Unity 마을: `내 던전` 팝업(던전별 상태, 시간당 유지비/수입, `재개` 버튼), 휴면 던전 수를 알리는 표시
  - 던전 우선순위: 플레이어가 순서를 정하고, 정산은 한 시간씩 모든 던전을 그 순서로 번갈아 처리한다(§4.2)
  - 휴면 던전은 탐험(플레이) 불가. 에디터에서 열어 수정하는 것은 허용
- **범위 밖**
  - 방문자 보너스, Gold 주간 한도, Gold 싱크(성장 재화 사용처). Gold는 쌓이기만 한다(`ECONOMY.md` §1, §3)
  - 던전 삭제와 운영 중단 UI, 던전 이름 짓기
  - 가져온(Imported) 던전의 운영. 남의 던전은 유지비도 수입도 없다
  - 건설 시간, 푸시 알림, 효과음, 정산 연출(떠오르는 글자 등)
  - `ECONOMY.md` 수치와 허용 범위 변경, 경제 시뮬레이터 변경(별도 선행 명세, 아래)

**선행 조건**: 던전을 여러 개 운영하므로 시뮬레이터가 다중 던전(합산 유지비, 우선순위 정산, 던전 개수 한도)을 먼저 검증해야 한다. 이를 다루는 `docs/specs/multi-dungeon-economy.md`가 끝나고 수치가 확정된 뒤에 이 명세를 구현한다. 그 명세가 정하는 던전 개수 한도 `EconomyTable.MaxDungeons`는 이 명세가 가져다 쓴다: **새 던전을 저장할 때 이미 `MaxDungeons`개이면 거부**한다(`SaveError.TooManyDungeons` 추가, 이미 있는 던전을 다시 저장하는 것은 막지 않는다). 이 게이트와 에디터의 안내 문구는 단계 ②에서 구현하고 시험한다.

## 3. 기준 문서
- `docs/design/GDD.md` §3(던전 건설 루프), §5.1, §9-1(휴면 확정)
- `docs/design/ECONOMY.md` §3(던전 비용, 유지비 정산 규칙, 던전 수입), §4(불변식 1, 2, 3, 5), §5
- `docs/decisions.md` 2026-12-08(던전 운영을 마을 경제 연결에서 뺌)
- `docs/specs/_archive/village-economy.md`(저장 파일, `VillageGame`), `docs/specs/_archive/m5-editor.md` §4.4(저장 게이트)
- 코드: `Core/Dungeon/DungeonOperation.cs`, `Core/Dungeon/DungeonCosts.cs`, `Core/Simulation/EconomySimulator.cs`(정산 순서의 기준)

## 4. 규칙과 모델

### 4.1 운영 대상
- `StorageKind.Saved`에 있는 던전은 모두 운영 대상이다. 각 던전은 자기 `DungeonOperation`을 갖는다. Draft와 Imported는 대상이 아니다.
- 던전의 시간당 유지비/수입은 저장된 던전 데이터에서 `DungeonCosts`로 계산한다(운영 상태 파일에는 적지 않는다. 파일 값은 신뢰하지 않는다는 ECONOMY §3 규칙).
- 운영은 던전이 **처음 저장된 시각**에 시작한다(`lastSettle` = 저장 시각). 그 시각까지의 건설비는 저장 게이트가 이미 받았다.

### 4.2 정산 순서
**① `village.Collect()` → ② 모든 던전을 한 시간씩, 매 시간 우선순위 순서로 정산**한다. 자원은 한 원장을 공유하므로 순서가 결과를 바꾼다. 던전별로 24시간을 한꺼번에 처리하면 앞 던전이 자원을 다 가져가 뒤 던전이 굶으므로 반드시 시간 단위로 번갈아 처리한다.
- **우선순위**는 플레이어가 정한 순서(목록 앞쪽이 먼저)다. 새로 저장한 던전은 맨 뒤에 붙는다. 자원이 모자라면 뒤쪽 던전부터 휴면에 든다.
- 던전마다 따로 판정한다: 한 던전이 못 내도 그 시간에 더 싼 뒤쪽 던전은 낼 수 있으면 계속 운영된다. 같은 시간 안에서 유지비는 우선순위대로 인출하고 수입(Gold)은 던전별로 유지비를 낸 직후 입금한다(Gold는 유지비 자원이 아니라 서로 영향이 없다).
- 각 던전의 정산 구간은 자기 `lastSettle`부터이고, 오프라인 상한 24시간과 초과분 버림은 던전별로 기존 규칙 그대로다. 던전마다 시작 시각이 다르면 시각 순서로, 같은 시각이면 우선순위 순서로 처리한다.
- 휴면은 자동으로 재개하지 않는다(시뮬레이터 봇은 접속 때 재개하지만 실제 플레이어는 직접 누른다. Q3).

### 4.3 정산 시점 (Unity `VillageGame`)
1. 마을 시작(`Load` 직후) 한 번
2. `Collect()`/`TryLevelUp()` 안에서 수령 직후
3. 마을 화면이 열려 있는 동안 60초마다 [임시](시계가 시간 경계를 넘었는지는 `Settle`이 판단하므로 호출 자체는 싸다)
4. 에디터에서 던전을 저장하기 **직전**: 이전 요율로 먼저 정산한 뒤 새 비용을 받고, 저장이 끝나면 새 요율을 적용한다(재저장으로 요율이 바뀌어도 지난 시간을 새 요율로 소급하지 않는다)
5. `재개` 버튼 직전

정산으로 잔액이나 상태가 바뀌면 `Save()`한다.

### 4.4 휴면과 재개
- 휴면 중에는 유지비가 쌓이지 않고 수입도 없다(기존 규칙).
- `재개`: 1시간분 유지비를 내면 Active가 되고 `lastSettle` = 지금. 모자라면 실패하고 부족하다는 것만 알린다.
- 휴면 던전은 마을에서 탐험으로 들어갈 수 없다. 에디터에서 열어 수정하는 것은 되고, 휴면 던전을 다시 저장해도 휴면은 풀리지 않는다(풀려면 `재개`). [임시]

### 4.5 Core 추가 API
- `DungeonOperation`: `OperationSnapshot Snapshot()`(`State`, `LastSettleUtc`, `DormantSinceUtc`, `DormantAccumulatedSeconds`), 복원 생성자 또는 `Restore(...)`. 값 검사(시각 UTC, 음수 없음, Active이면 `DormantSince` 무의미)를 통과한 스냅샷만 받는다. 기존 `Settle/Resume/DormantDuration` 동작과 기존 시험 기대값은 바꾸지 않는다.
- `TrySettleHour()`, `DungeonOperations`(시간 번갈아 정산: `Add/Remove/Resume/Get/Order/SettleAll/SetRates`)는 선행 명세 `multi-dungeon-economy.md` §4.1에서 이미 만들어져 있다. 이 명세는 거기에 `MoveUp(key)`/`MoveDown(key)`와, 스냅샷 상태로 던전을 추가하는 복원용 `Add` 오버로드를 더한다. `Core/Village`는 이것을 참조하지 않는다(규칙 3). 마을 저장과의 연결은 Unity `VillageGame`이 한다.
- 요율 변경(`SetRates`)은 정산이 끝난 직후에만 부른다는 전제를 문서화하고 시험으로 보호한다.

### 4.6 저장 형식 (`village.json` schemaVersion 2)
```json
{ "schemaVersion": 2,
  "balances": { "wood": 50, "stone": 0, "gold": 0 },
  "buildings": { "...": "v1과 같음" },
  "lastCollectUtc": "2026-12-11T00:00:00Z",
  "dungeonOrder": ["<key>", "..."],
  "dungeons": { "<key>": { "state": "active", "lastSettleUtc": "...", "dormantSinceUtc": null, "dormantSeconds": 0 } } }
```
- 한 파일에 넣는 이유: 잔액과 운영 상태가 따로 저장되면 그 사이 종료 때 이중 차감/이중 입금이 생길 수 있다(§8 Q2).
- `dungeonOrder`는 우선순위 순서(앞이 먼저)이고 `dungeons`의 키 집합과 정확히 같아야 한다(중복, 빠진 키, 모르는 키는 `Malformed`).
- v1 파일은 `dungeons`와 `dungeonOrder` 없음으로 읽는다(= 운영 중인 던전이 없음). 읽은 뒤 첫 저장부터 v2로 쓴다.
- 읽을 때 검사: `state`는 `active`/`dormant`, 키는 `StorageKey.IsValid`, 시각은 UTC ISO 8601, `dormantSeconds` 0 이상 유한. 위반은 기존 오류 코드(`Malformed`/`OutOfRange`/`BadTime`) 재사용. 알 수 없는 필드는 무시(기존 [임시]와 같음).
- **파일에 던전이 없는데 `Saved`에는 있는 경우**(v1에서 올라온 기존 던전, 손으로 지운 파일): 읽을 때 `lastSettle` = 지금으로 운영을 새로 시작한다. 지난 시간을 소급 정산하지 않는다. 반대(파일에는 있고 `Saved`에는 없음)는 그 항목을 버린다. 새로 운영을 시작하는 던전은 우선순위 맨 뒤에 붙이고, 여럿이면 키 순서로 붙인다.

### 4.7 Unity: `내 던전` 팝업
- 마을 화면 왼쪽 버튼 줄(`던전 만들기`, `가져온 던전`)에 `내 던전` 버튼을 더한다. `가져온 던전` 팝업(`ImportedPopup` 계열)과 같은 구조를 따른다.
- 목록은 우선순위 순서다. 한 줄: 던전 키(이름은 아직 없음), `▲`/`▼` 순서 버튼(맨 위/맨 아래에서는 해당 방향 비활성), 상태(`운영 중`/`휴면`), `-유지비/h`, `+Gold/h`, 휴면이면 `재개` 버튼과 휴면 시간, `탐험` 버튼(휴면이면 비활성).
- 휴면이 하나라도 있으면 마을 화면 상태 영역에 `휴면 던전 n개` 표시(마을 배너 재사용).
- 문구는 `UiTextEn`/`UiTextKo` 키, 색과 크기는 `UiTheme`.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 통과(기존 870 + 새 시험) | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 890개 이상 |
| 2 | 운영 스냅샷 왕복: `Snapshot` → 검사 → 복원 후 같은 입력에서 같은 정산 결과 | 1과 같음(`DungeonOperationSnapshotTests`) | 통과 |
| 3 | 분할 정산 결정성: 저장/복원을 사이에 낀 정산 총량 = 한 번에 정산한 총량(상한 이내) | 1과 같음 | 통과 |
| 4 | 여러 던전 정산이 키 순서로 결정적이고 보존 법칙(`VerifyConservation`)이 유지된다 | 1과 같음 | 통과 |
| 5 | §6의 잘못된 저장 파일이 모두 지정한 오류 코드로 거부된다. v1 파일은 계속 읽힌다 | 1과 같음 | 통과 |
| 5b | 우선순위: 같은 자원을 두 던전이 다툴 때 앞 순서가 먼저 받고 뒤 순서가 먼저 휴면한다. 시간 단위로 번갈아 정산한다(한 던전이 24시간을 독점하지 않는다). 순서 변경이 정산 결과에 반영된다. 더 싼 뒤쪽 던전은 계속 운영된다 | 1과 같음 | 통과 |
| 6 | 휴면 규칙: 유지비 부족 → 휴면 → 휴면 중 쌓임 없음 → 재개(1시간분) → 재정산. 요율 변경이 소급되지 않는다 | 1과 같음 | 통과 |
| 7 | Unity EditMode 통과(기존 1093 + 새 시험) | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 |
| 8 | Unity PlayMode 통과: 던전 저장 → 시간 경과 → 마을 열기에서 유지비/수입 반영 → 자원 고갈로 휴면 → 수령 후 재개 → 재시작 후 상태 유지, 휴면 중 탐험 불가 | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0, 결과 파일이 방금 수정됨 |
| 9 | Core 순수성: `Core/`에 `UnityEngine`, `DateTime.Now/UtcNow`, `System.Random` 없음 | 기존 순수성 점검 | 0건 |
| 10 | Village가 Dungeon을 참조하지 않음 | `Get-ChildItem Assets/Scripts/Core/Village -Recurse -Filter *.cs \| Select-String 'DBV.Core.Dungeon'` | 0건 |
| 11 | 선행 명세가 정한 시뮬레이터 판정(다중 던전 포함)이 이 구현 뒤에도 그대로 통과(이 명세는 수치와 시뮬레이터를 건드리지 않음) | `RealSimulation_AllJudgedChecksPass`(1에 포함) | 통과 |
| 12 | 새 화면 문구가 리터럴이 아님 | `UiLiteralTests` | 통과 |
| 13 | 사람 점검: 던전 저장 후 시간 건너뛰기(`+8h`)로 유지비와 Gold 변화, 자원을 비워 휴면, 재개, 재시작 후 유지 | 수동 | 사람이 확인 |

## 6. 검증 데이터
- **잘못된 저장 파일**(Core 시험에 문자열로 둔다): `schemaVersion` 3 → `UnsupportedVersion`, `dungeons`가 배열 → `Malformed`, `dungeonOrder`와 `dungeons`의 키가 다름 → `Malformed`, `state` "sleeping" → `Malformed`, 키 `../x` → `Malformed`, `lastSettleUtc` "어제" → `BadTime`, `dormantSeconds` -1 → `OutOfRange`.
- **골든**: 첫 던전 기준(`ECONOMY.md` §3, 요율은 `DungeonCosts`가 계산) 던전 1개를 24시간 정산한 잔액 변화 1건, 자원이 모자라 N시간째에 휴면에 드는 케이스 1건. 값은 시험 작성 때 손 계산으로 확인해 고정한다.
- **불변식**: ECONOMY §4 1(음수 없음), 2(보존), 3(결정성), 5(상한, 역행 시계에서 정산 0)를 스냅샷 복원을 낀 경로로 다시 확인.
- **기존 시험**: v1 읽기 시험과 `DungeonOperation` 기존 시험의 기대값은 바꾸지 않는다. 단 `VillageSave.Write` 골든 문자열은 `schemaVersion`이 2가 되므로 바뀐다(§8 Q2에서 정한 대로 이유를 커밋 메시지에 적는다).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 정산 주기(마을 화면) | 60초 | 마을 HUD 상수 |
| 재저장해도 휴면 유지 | 예 | `DungeonOperations` |
| 새 던전의 기본 우선순위 | 맨 뒤 | `DungeonOperations.Add` |
| 운영 상태가 없는 기존 던전 | 지금부터 새로 시작 | `VillageGame` |
| 모르는 필드 | 무시 | `VillageSave.TryRead` |

## 8. Open Questions
> 2026-12-11 사람이 결정했다. 남은 항목 없음. (구현 시작은 선행 명세에서 던전 개수 한도와 다중 던전 허용 범위가 정해진 뒤다.)
- [x] Q1. `Saved`의 던전 전부를 각각 운영한다(§4.1). 하나로 제한하지 않는다(만들어 놓고 운영 못 하는 던전은 건설 비용 낭비). 그래서 시뮬레이터의 다중 던전 검증이 선행 조건이다.
- [x] Q2. `village.json`을 `schemaVersion` 2로 올려 한 파일에 저장한다(§4.6). `VillageSave.Write` 골든 문자열 기대값이 바뀌고, 이유(스키마 변경)를 커밋 메시지에 적는다. v1 읽기는 유지한다.
- [x] Q3. 휴면 재개는 수동(`재개` 버튼, 1시간분 유지비).
- [x] Q4. 휴면 던전은 탐험을 막고 에디터 수정은 허용한다(§4.4).
- [x] Q5. 기존에 저장한 던전은 업데이트 시점부터 운영을 새로 시작한다(소급 없음, §4.6).
- [x] Q6. 던전 우선순위는 플레이어가 지정한다(`▲`/`▼`, 기본은 저장한 순서). 정산은 시간 단위로 번갈아 한다(§4.2).

## 9. 제약
- Core는 UnityEngine 참조 금지, `IClock` 주입, 새 패키지 금지.
- `Core/Village`는 `Core/Dungeon`을 참조하지 않는다. 운영 상태를 마을 파일에 싣는 연결은 Unity `VillageGame`(양쪽을 아는 곳)이 한다. 둘은 `Core/Economy`의 `ILedger`/`Resources`/`Reasons`로만 만난다.
- `EconomyTable` 수치와 `ECONOMY.md`, 시뮬레이터는 이 명세에서 바꾸지 않는다(선행 명세의 일). 필요하면 `docs/PROPOSALS.md`에 쓴다.
- 새 화면 문구는 `UiText` 키, 색·크기는 `UiTheme`, 시각 오브젝트는 `ArtManifest.Create`.
- 씬/프리팹 YAML을 텍스트로 고치지 않는다.

## 10. 단계와 구현 상태
| 단계 | 내용 | 점검 |
|---|---|---|
| ① | Core: `DungeonOperation` 스냅샷/복원, `DungeonOperations`에 순서 바꾸기와 복원 추가, `VillageSave` v2 + 시험 | 조건 1~6, 9~11 |
| ② | Unity: `VillageGame`에 운영 연결(정산 시점 §4.3, 저장), 에디터 저장 직전 정산과 요율 갱신 | 조건 7, 8(저장/정산) |
| ③ | Unity: `내 던전` 팝업, 재개, 휴면 표시, 탐험 막기 | 조건 7, 8, 12, 사람 점검(13) |

- 구현 커밋: (구현 후 기록)
