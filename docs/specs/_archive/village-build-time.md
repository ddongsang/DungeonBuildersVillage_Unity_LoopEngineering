# 마을 건설 시간 — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-12-16
> 구현 상태: 1~3단계 완료, 사람 점검 통과. 구현 커밋 `bc876cb`, `5c77da1`, `f38765d`, `741d72f`.
> 기획은 `docs/design/GDD.md` §3/§6, `docs/design/ECONOMY.md` §2 "건설 시간", 결정은 `docs/decisions.md` 2026-12-15. 이 명세는 구현 방법만 다룬다.

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5). 단, §5의 사람 점검 항목은 제외(대화 모드 전용)
- [x] (c) 검증 데이터(불변식, 골든)가 정의돼 있다 (§6)

## 1. 목적
마을 건물의 건설/업그레이드에 시간을 둔다. 시작 때 비용을 내고, 시간이 끝나면 **완료 대기**가 되며, 플레이어가 건물을 눌러야 레벨이 오르고 모델이 바뀐다. 레벨이 바뀌는 시각이 누른 시각 하나뿐이라 생산 정산을 나눌 필요가 없다.

## 2. 범위
- **포함**: Core 건설 상태(`VillageModel`), 건설 시간 표(`EconomyTable`), 저장 형식 v3(v1, v2 읽기 유지), 시뮬레이터 봇 변경과 재측정, `VillageGame` 연결, 마을 HUD와 월드(진행 바, 완료 아이콘, 누르면 완료 + 수령, 완료 알림), 시험.
- **범위 밖**: 던전 건설(즉시 그대로), 시간 단축(Gold 등), 건설 취소/환불, 동시 건설 3개 이상(건물이 2종뿐이라 의미 없음), 건설 중 전용 모델 아트(placeholder), 푸시 알림, 건설 시간 표의 최종 조정(측정 뒤 사람이 정한다).

## 3. 기준 문서
`design/ECONOMY.md` §2(건설 시간 규칙 6가지), `design/GDD.md` §3/§6, `specs/_archive/village-economy.md`(마을 모델/저장), `specs/_archive/village-feedback.md`(아이콘, 클릭, 떠오르는 글자), `specs/multi-dungeon-economy.md`(시뮬레이터), `decisions.md` 2026-12-14(자동 수령 없음), 2026-12-15.

## 4. 규칙과 모델

### 4.0 단계
1. **Core (루프, `/goal` 하나로 1~2단계를 이어서)**: 건설 시간 표, `VillageModel` 건설 상태, `VillageSnapshot`/`VillageSave` v3, Core 시험, 그리고 Unity가 컴파일되도록 하는 임시 다리(§4.5).
2. **시뮬레이터 (루프)**: 봇이 건설 슬롯을 쓰도록 바꾸고 허용 범위를 재측정한다. 범위를 벗어나면 멈춰서 사람에게 보고한다(§8).
3. **Unity (대화 모드, 단계 끝마다 멈춰 검토)**: `VillageGame`, HUD, 월드 클릭/진행 바/완료 아이콘/알림, 시험. 임시 다리를 걷어낸다.

1~2단계가 끝났을 때 **게임 동작은 지금과 같아야 한다**(건설이 즉시 완료되는 것처럼 보임). 사람이 보는 변화는 3단계에서 시작한다.

### 4.1 건설 시간 표 (`EconomyTable`)
- `BuildSeconds`: `long[]`, 길이 = `MaxBuildingLevel`(10). 인덱스 L-1 = 레벨 L로 올리는 시간(초). 값은 `ECONOMY.md` §2 표 그대로: 60, 300, 900, 1800, 3600, 7200, 14400, 28800, 43200, 86400. 두 건물이 같은 표를 쓴다.
- `MaxConcurrentBuilds = 2`(2026-12-15 결정, `docs/PROPOSALS.md` P-V-2 선택지 (a)). 건물이 2종이라 두 건물이 동시에 건설될 수 있다는 뜻이다. **한 건물은 동시에 하나만 건설한다**(건설 중이거나 완료 대기인 건물은 다시 시작할 수 없다).
- 둘 다 `[임시]`, 사람이 소유한다. 시험이 `ECONOMY.md` 표와 같은지 지킨다(§6).
- `VillageModel.BuildSeconds(type, targetLevel)`: 표 조회, 범위 밖이면 `ArgumentOutOfRangeException`(`LevelCost`와 같은 규칙).
- 시험과 도구용으로 `BuildTimeTable`(길이 10의 초 배열을 감싼 작은 클래스)을 두고 `VillageModel` 생성자의 선택 인자로 받는다. 기본값은 `EconomyTable.BuildSeconds`. `BuildTimeTable.Instant`(모두 0)는 시험 전용이고, 게임 코드(`Assets/Scripts`)는 쓰지 않는다(시험이 막는다, §6).

### 4.2 건설 상태 (`VillageModel`)
- 건물마다 `DateTime? _buildEnd`(종료 시각, 없으면 건설 안 함). 레벨은 **완료 때만** 오른다.
- `enum BuildPhase { None, Building, Ready }`. `Phase(type)`: `_buildEnd`가 없으면 None, 있고 `clock.UtcNow < _buildEnd`면 Building, 아니면 Ready. 종료 시각과 같은 순간은 Ready.
- 조회: `BuildEndUtc(type)`, `BuildRemaining(type)`(Building이면 종료까지, 아니면 0), `BuildProgress(type)`(시작 = 종료 - 그 레벨의 건설 시간, 0~1로 자름. 시계가 시작보다 거꾸로 가도 0), `IsBuildSlotBusy`(Building 또는 Ready인 건물이 `MaxConcurrentBuilds` 이상).
- `CanStartBuild(type)`: 최대 레벨 아님, 슬롯이 비어 있음(Building 또는 Ready인 건물 수가 `MaxConcurrentBuilds` 미만), 그 건물 자신이 Building/Ready가 아님, `(잔액 + 미수령)`이 다음 레벨 비용을 덮음. 상태와 원장을 바꾸지 않는다.
- `TryStartBuild(type)`: 위 조건을 만족하지 못하면 false이고 아무 것도 바꾸지 않는다(`Collect`도 하지 않는다). 만족하면 먼저 `Collect()`, 비용을 `TryDebit`(이유 `VillageBuild`/`VillageUpgrade`는 레벨 0 여부로 지금과 같게), `_buildEnd = now + BuildSeconds`. 레벨은 그대로다.
- `CanCompleteBuild(type)`: `Phase == Ready`.
- `TryCompleteBuild(type)`: Ready가 아니면 false(아무 것도 안 바꿈). Ready면 **먼저 `Collect()`**(쌓인 양은 이전 레벨 기준으로 확정되어 입금), 그다음 `_levels++`, `_buildEnd = null`. 돌려주는 수령량은 `out Resources collected`.
- **기존 `TryLevelUp`/`CanLevelUp`은 삭제한다.** 호출하던 곳(시뮬레이터, `VillageGame`, HUD, 시험)은 새 API로 옮긴다.
- 생산 계산(`Compute`, `PendingProduction`)은 **바꾸지 않는다**. 레벨이 완료 때만 바뀌므로 건설 중과 완료 대기 중에는 자연히 이전 레벨(새 건물은 0)로 생산한다. 오프라인 24시간 상한은 생산에만 적용되고 `_buildEnd`는 상한과 무관하다.
- `CanEventuallyAfford`(교착 점검)는 그대로 둔다. 슬롯이 차 있어도 Ready는 비용 없이 풀리고 Building은 시간이 지나면 Ready가 되므로 영구 교착이 없다(불변식 §6 N5).

### 4.3 저장 (`VillageSnapshot`, `VillageSave`)
- `VillageSnapshot`에 건물별 `DateTime? BuildEndUtc(type)`를 더한다. 기존 생성자는 건설 없음으로 남기고, 새 생성자 `(levels, carry, lastCollectUtc, buildEnds)`를 더한다. `IsValid`: 종료 시각이 있는 건물의 레벨이 `MaxBuildingLevel` 미만, 종료 시각이 있는 건물 수가 `MaxConcurrentBuilds` 이하.
- `VillageSave.SchemaVersion = 3`, 가장 오래된 지원 버전은 1 그대로. 건물 노드에 `"buildEndUtc"`(시각 문자열 또는 `null`)를 더한다. **v3는 필드가 필수**(없으면 `Malformed`), v1, v2는 필드가 없고 건설 없음으로 읽는다. 시각 형식은 기존 `TimeFormat`.
- 읽기 오류: 시각 문자열 형식이 틀리면 `BadTime`, 위 `IsValid` 위반(최대 레벨 건물의 건설, 동시 건설 한도 초과(한도 2이면 건물이 2종뿐이라 나올 수 없음))은 `OutOfRange`.
- 건설 종료 시각이 아주 먼 미래여도 오류가 아니다(`lastCollectUtc`가 미래인 경우와 같은 취급: 시계가 따라잡을 때까지 그 건물이 멈출 뿐이다).
- `Write`는 항상 v3로 쓴다. 던전 운영 부분은 변경 없음. `VillageModel.Restore`는 종료 시각을 복원한다.

### 4.4 시뮬레이터 (`EconomySimulator`, `MultiDungeonSimulator`)
- 모든 봇은 `TryLevelUp` 대신 `TryStartBuild`/`TryCompleteBuild`를 쓴다. 봇이 행동하는 시점에 **먼저 Ready인 건물을 완료**하고, 그다음 시작을 시도한다. 한 번 행동에 시작할 수 있는 건설은 슬롯 때문에 최대 1개다(`while` 반복은 1회 시도로 바뀐다).
- 최적 봇은 매분 행동하므로 Ready가 되는 분에 바로 완료한다. 방치 봇(24시간마다 접속)과 낭비 봇은 접속 때만 완료하고 시작한다. 그러므로 방치 봇은 접속마다 건설 한 번(완료 + 새 시작)이 한계다.
- `TryOptimalPurchases`의 레벨 0 건물 건설은 슬롯이 비어 있을 때만 시도한다. 던전 건설 비용을 낼 수 있으면 건설 슬롯과 무관하게 먼저 던전을 짓는다(기존 순서 유지).
- 리포트에 건설 시작/완료 횟수를 더한다(기존 항목은 유지). 기존 허용 범위 판정(`Judge`)은 바꾸지 않는다. 범위를 못 지키면 §8.

### 4.5 임시 다리 (1~2단계 동안만)
`TryLevelUp`/`CanLevelUp` 삭제로 Unity 코드(`VillageGame`, `VillageHud`, `VillageBootstrap`)가 컴파일되지 않는다. 1단계에서 아래 최소 변경만 한다.
- `VillageModel` 생성과 `Restore`에 `BuildTimeTable`을 넘길 수 있게 하고(4.1), `VillageGame`은 `BuildTimeTable.Instant`를 넘긴다. 파일에 `[임시] 3단계에서 제거` 주석을 단다.
- `VillageGame.TryLevelUp(type)`은 이름과 동작을 유지하되 속은 `Model.TryStartBuild` 뒤 바로 `Model.TryCompleteBuild`다(건설 시간 0이라 Ready가 즉시다). `VillageHud`의 `CanLevelUp`은 `CanStartBuild`로 바꾼다. `VillageBootstrap`은 `VillageGame.TryLevelUp`을 그대로 쓰므로 바꾸지 않는다.
- 위 외의 Unity 변경은 하지 않는다. Unity 시험의 기대값은 바뀌지 않아야 한다.

### 4.5b `VillageGame` (3단계, 임시 다리 대신)
- `TryLevelUp` → `TryStartBuild(type)`: `SettleDue()` 뒤 `Model.TryStartBuild`, 성공하거나 정산했으면 저장.
- 새 `CompleteBuild(type)`: `Model.TryCompleteBuild`(수령 포함) → `SettleDue()` → 저장. 돌려주는 값은 성공 여부와 수령량.
- 읽기(`Load`)로 복원한 직후 Ready인 건물이 있어도 아무 것도 자동으로 하지 않는다(눌러야 한다).

### 4.6 화면 (`VillageBootstrap`, `VillageView`, `VillageHud`)
- **HUD 줄**: 건물마다 상태를 보여 준다. None: 지금처럼 "다음 레벨 비용" + 건설/업그레이드 버튼(슬롯이 차 있으면 비활성). Building: "건설 중 H:MM:SS". Ready: "완료됨 · 눌러서 적용". 시간 표기 규칙은 하나로 `UiText`에 둔다.
- **월드 클릭**(`ClickWorld`): 빈 터(레벨 0, 건설 안 함) → `StartBuild`. 지어진 건물이 Ready → `CompleteBuild`(완료 + 전체 수령, 떠오르는 글자는 수령량 `+N`과 완료 문구). 지어진 건물이 Building 또는 None → 전체 수령(지금처럼). 레벨 0 터가 Building이면 눌러도 아무 일 없고 남은 시간을 알림으로 보여 준다. Ready인 레벨 0 터도 눌러서 완료한다(터의 판정 영역은 지금 규칙을 그대로 쓴다).
- **진행 바**: Building인 건물(레벨 0 터 포함) 위에 가로 막대 두 겹(바탕, 채움)을 `ArtManifest`를 거친 solid-color placeholder로 세운다. 채움 길이 = `BuildProgress`. `Tick`에서 갱신하고 `ObjectCount`에는 세지 않는다(미수령 아이콘과 같은 규칙).
- **완료 아이콘**: Ready인 건물 위에 placeholder 구와 흔들림(미수령 아이콘과 같은 방식, ID `village.ready`, `ASSET_REQUESTS.md`에 등록). 미수령 아이콘과 겹치지 않게 서로 다른 높이에 둔다.
- **완료 알림**: 앱이 열려 있는 동안 Building → Ready로 바뀐 것을 `RefreshEconomy`가 감지하면 배너(`BannerText`)로 알린다(건물 이름 포함). 로드 직후 이미 Ready였던 건물은 알림 없이 아이콘만 보인다.
- 모든 화면 문구는 `UiText` 키로, `UiTextEn`/`UiTextKo`에 같이 추가한다. 색, 크기는 `UiTheme`에서 가져온다.
- 개발용 시간 건너뛰기(`OffsetClock`)는 그대로 쓰고, 건설 완료도 이 버튼으로 확인한다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 전부 통과, 새 시험 포함 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 N개(§6 시험 전부 포함, 단계 종료 때 기록) |
| 2 | Core 순수성 | 마일스톤 명세의 순수성 점검 패턴(주석 줄 제외) | 일치 0 |
| 3 | `BuildTimeTable.Instant`는 임시 다리(1~2단계)에서는 `VillageGame.cs`에만, 3단계 뒤에는 `Assets/Scripts` 어디에도 없다 | `Get-ChildItem Assets/Scripts -Recurse -Filter *.cs \| Select-String 'BuildTimeTable\.Instant'` | 1~2단계: 일치가 `VillageGame.cs`뿐. 3단계 뒤: 0 |
| 4 | 시뮬레이터가 건설 시간 아래에서 허용 범위를 판정 | `test-core.ps1`의 시뮬레이터 시험(`RealSimulation_AllJudgedChecksPass` 등) | 통과, 또는 §8의 보고 절차를 거친 상태 |
| 5 | Unity EditMode (1~2단계 끝: 동작 변화 없음 확인, 3단계 끝: 새 시험 포함) | `powershell -File scripts/test-unity.ps1` | 종료 코드 0, 결과 XML에서 `failed=0` |
| 6 | Unity PlayMode | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0, `total` > 0, 결과 파일 수정 시각이 방금 |
| 7 | 기존 시험 기대값 변경은 이유가 커밋 본문에 있다 | `git log` 본문 확인 | 변경된 기대값마다 이유 기재 |
| 8 | 사람 점검(대화 모드, 명령으로 판정 안 함) | 마을 실행: 빈 터 건설 → 진행 바 → `+1h` 버튼으로 시간 건너뛰기 → 완료 아이콘과 알림 → 건물 누름 → 레벨과 모델 변경 → 재시작 후 상태 유지 | 사람이 확인 |

## 6. 검증 데이터
**Core 시험 (새 파일 `Assets/Tests/Core/Village/BuildTimeTests.cs` 등, 순수 NUnit)** — `ManualClock`, `Ledger`, 기본 표
- T1 표: 길이 == `MaxBuildingLevel`, `ECONOMY.md` §2 값과 같다(60, 300, …, 86400), 모두 양수, 단조 증가(같거나 큼).
- T2 시작: 비용만큼 차감, 레벨 그대로, `Phase == Building`, 종료 = 시작 + 표 값. 원장 이유가 건설(레벨 0)/업그레이드.
- T3 시작 거부(잔액 부족, 최대 레벨, 같은 건물이 Building, 같은 건물이 Ready(중복 시작 금지, 종료 시각과 비용 불변)): false, 잔액과 상태 불변, `Collect` 없음.
- T4 Building 중 `TryCompleteBuild` false. 종료 시각 직전은 Building, 같은 순간은 Ready.
- T5 완료: 먼저 이전 레벨 기준으로 수령, 그다음 레벨 +1, 슬롯 해제, 수령량이 돌아온다. 완료 직후 다른 건물을 시작할 수 있다.
- T6 생산: 건설 중과 완료 대기 중에는 이전 레벨 생산률, 레벨 0 건물은 0. 완료 후 새 레벨 생산률.
- T7 오프라인: 24시간 넘게 지나도 건설은 정확히 종료 시각에 Ready, 생산 수령량은 24시간 상한(기존 규칙).
- T8 시계가 거꾸로 가면 완료되지 않고 `BuildProgress`는 0 아래로 내려가지 않는다.
- T9 `BuildProgress`: 시작 0, 절반 0.5, 종료 1.
- T10 불변식: 시작과 완료를 섞은 무작위 열(고정 시드) 뒤에도 보존 법칙, 음수 잔액 없음, 같은 입력은 같은 결과.
- T11 `BuildTimeTable.Instant`로 만든 마을은 시작 후 시계를 안 옮겨도 바로 Ready이고, 완료하면 이전의 즉시 건설과 같은 상태(레벨, 잔액)다.

**저장 시험 (`VillageSaveTests` 확장)**
- S1 v3 왕복: 건설 중인 건물이 있는 상태와 없는 상태. `Snapshot` → `Write` → `TryRead` → `Restore`가 같은 상태.
- S2 v1, v2 파일은 건설 없음으로 읽힌다(기존 샘플 문자열 유지).
- S3 거부: v3에서 `buildEndUtc` 없음 `Malformed`, 시각 형식 오류 `BadTime`, 최대 레벨 건물에 건설 `OutOfRange`, 두 건물 모두 건설 `OutOfRange`, 버전 4 `UnsupportedVersion`.
- S4 골든: `VillageSave.Write` 결과 문자열이 새 형식(schemaVersion 3, `buildEndUtc` 포함)과 일치.
- **기대값 변경 허용 목록**(이유: `ECONOMY.md` §2 건설 시간 추가, 저장 형식 v3): `VillageSave.Write` 골든 문자열, "지원하지 않는 버전" 시험의 버전 값(3 → 4), 건설 완료 시점을 시계 이동 없이 맞추던 시험 중 `BuildTimeTable.Instant`로 옮기면 기대값이 바뀌지 않는 것은 변경하지 않는다. 그 밖의 기대값을 바꿔야 하면 멈추고 보고한다.

**시뮬레이터 시험**: 봇 3종과 다중 던전 봇의 리포트에 건설 횟수가 나온다. 정산, 보존, 결정성 시험은 그대로 통과해야 한다.

**Unity 시험**
- EditMode: `VillageGame.TryStartBuild`/`CompleteBuild` 저장 확인, 완료 직전/직후, Load 후 Ready 유지, 시작 거부 때 저장하지 않음.
- PlayMode: 빈 터 클릭 → 건설 시작, 진행 바 길이가 시간에 따라 변함(훅 `BuildBarFill`), Ready 아이콘 표시(훅 `ReadyIconShown`), Ready 건물 클릭 → 레벨 +1과 수령, Building 건물 클릭은 수령만, 슬롯이 찬 동안 다른 터 클릭 무반응, 완료 알림 배너. 새 문구는 `UiLiteralTests`를 통과해야 한다.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 건설 시간 표 | 60, 300, 900, 1800, 3600, 7200, 14400, 28800, 43200, 86400초 | `EconomyTable.BuildSeconds` |
| 동시 건설 수 | 2 | `EconomyTable.MaxConcurrentBuilds` |
| 진행 바 크기와 높이, 완료 아이콘 높이와 흔들림 | 구현 때 정하고 이 표에 기록 | `UiTheme` / `VillageView` 상수 |
| 완료 알림 배너 시간 | 기존 `BannerText` 5초 | `VillageBootstrap` |
| 진행 시작 시각 | 종료 시각 - 그 레벨의 표 값(저장은 종료 시각만) | `VillageModel.BuildProgress` |

## 8. Open Questions
> 루프는 여기에 남은 항목을 임의로 정하지 않는다.
- (없음) 단, **시뮬레이터 재측정(4.4)에서 허용 범위(`ECONOMY.md` §5)를 못 지키면** 에이전트는 표나 범위를 고치지 않는다. 측정 결과와 원인을 보고하고 사람이 건설 시간 표(`[임시]`)를 조정하거나 범위를 바꾸도록 `docs/PROPOSALS.md`에 쓴다. 그 상태에서는 4번 조건을 "보고 완료"로 판정한다.

## 9. 제약
- Core는 `UnityEngine` 참조 금지, 새 패키지 금지, 결정성(`IClock`만 사용, `DateTime.Now`/`UtcNow` 직접 사용 금지). Village와 Dungeon은 서로를 참조하지 않는다.
- 새 화면 문구는 `UiText` 키, 새 시각 오브젝트는 `ArtManifest.Create`로만(리터럴, `CreatePrimitive` 금지: 시험이 막는다). 새 아이콘 ID는 `ASSET_REQUESTS.md`에 등록하고 placeholder로 진행한다.
- Unity 코드에 `DungeonSolver|PuzzleModel|DungeonValidator|DungeonCosts|TryDebit|.Credit(` 문자열을 쓰지 않는다(주석 포함, 기존 점검 패턴).
- 1~2단계 루프가 건드릴 수 있는 곳: `Assets/Scripts/Core/Economy`, `Core/Village`, `Core/Simulation`, `Assets/Tests/Core`, 임시 다리용 `Assets/Scripts/Unity/Village/VillageGame.cs`와 `VillageHud.cs`(4.5의 변경만), `docs/PROPOSALS.md`, `docs/progress.md`. 화면(`VillageBootstrap` 클릭, 진행 바, 아이콘)은 3단계다.
- `scripts/`, `Tools/CoreTests/*.csproj`, `.asmdef`, `ProjectSettings`, `Packages/manifest.json` 수정 금지. 새 `.cs`의 `.meta`는 Unity가 만든 것을 함께 커밋한다.
- 각 단계(4.0) 끝에서 멈추고 사람의 검토를 받는다. 커밋은 `git-commit` 스킬로, 문서는 코드보다 먼저 `docs:` 커밋.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `bc876cb`, `5c77da1`, `f38765d`, `741d72f`
- 1~2단계는 `docs/LOOPS.md`의 "마을 건설 시간 1~2단계" `/goal`로 돌린다(조건 1~7, 시작 전 `git status` 깨끗). 3단계는 루프 뒤에 대화 모드로 진행한다(조건 8은 사람 점검).
