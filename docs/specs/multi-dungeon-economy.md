# 다중 던전 경제 검증 — 구현 명세

> 상태: 구현됨(①②③, 커밋 전, 사람 점검 대기) · 마지막 업데이트: 2026-12-11 (Q1~Q4 결정: 한도 3, 허용 범위는 `ECONOMY.md` §3, §5)
> 대화 모드로 단계별 진행한다(①→②→사람 결정→③). `docs/specs/_archive/dungeon-operation.md`의 선행 명세다.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

## 1. 목적
지금 경제 시뮬레이터는 던전 1개만 검증한다. 게임은 저장한 던전을 모두 운영하므로(`dungeon-operation.md` Q1) 유지비가 합산되고 같은 자원을 두고 던전끼리, 그리고 마을 업그레이드와 새 던전 건설이 다툰다. 이 명세는 (1) 여러 던전의 시간 단위 번갈아 정산 규칙을 Core에 만들고, (2) 시뮬레이터에 다중 던전 봇을 더해 N=1..5개일 때의 건설 시간과 휴면 비율을 **측정**하고, (3) 사람이 측정값을 보고 던전 개수 한도와 허용 범위를 정한 뒤 판정에 반영한다.

## 2. 범위
- **포함**
  - Core: `DungeonOperations`(여러 `DungeonOperation`을 우선순위 순서로 시간 단위 번갈아 정산). `dungeon-operation.md` §4.2, §4.5의 정산 규칙을 여기서 먼저 만든다
  - 시뮬레이터: 다중 던전 봇 2종(최적, 방치), N=1..5 측정 리포트(INFO)
  - 측정 뒤: 사람이 정한 개수 한도 상수 `EconomyTable.MaxDungeons`와 다중 던전 허용 범위 판정
  - 시뮬레이터 안에서의 우선순위는 던전을 지은 순서다(플레이어가 순서를 바꾸는 UI와 저장은 `dungeon-operation.md`)
- **범위 밖**
  - 마을 화면, 저장 파일, UI, 운영 상태 저장(전부 `dungeon-operation.md`)
  - 실제 게임에서 개수 한도를 막는 저장 게이트(`dungeon-operation.md`가 이 명세의 `MaxDungeons`를 가져다 쓴다)
  - 던전 확장 싱크 설계(방 추가, 방 비용 누진, Gold 싱크). 보류 중인 별도 설계이며 낭비 봇은 그대로 판정에서 제외한다
  - 방문자 보너스, Gold 주간 한도
  - 수치 조정(마을 생산, 비용, 유지비, 수입). 측정 결과가 범위를 못 맞추면 사람이 결정한다

## 3. 기준 문서
- `docs/design/ECONOMY.md` §3(던전 비용, 유지비 정산, 수입), §4(불변식), §5(허용 범위), §6(시뮬레이터 요구)
- `docs/specs/_archive/dungeon-operation.md` §4.2(시간 번갈아 정산, 우선순위)
- `docs/specs/_archive/m3-economy.md`, `docs/decisions.md` 2026-11-19(낭비 봇 무한 누적), 2026-11-17(오프라인 상한)
- 코드: `Core/Simulation/EconomySimulator.cs`, `Core/Dungeon/DungeonOperation.cs`

## 4. 규칙과 모델

### 4.1 Core: 시간 단위 번갈아 정산 (`Core/Dungeon/DungeonOperations.cs`)
- `DungeonOperation.TrySettleHour()`: 처리할 완전한 1시간이 남아 있으면 그 1시간을 정산하고 true. 정산이 상한(24시간)을 넘는 분량은 기존 규칙대로 **버린다**(`lastSettle`은 경과한 전체 시간만큼 앞으로 간다). 기존 `Settle()`은 이것을 반복해 만들되 결과는 바뀌지 않는다(기존 시험으로 보호).
- `DungeonOperations(ILedger ledger, IClock clock)`: `Add(key, upkeepPerHour, incomePerHour)`(우선순위 맨 뒤, `lastSettle` = 지금), `Remove(key)`, `Resume(key)`, `Get(key)`, `Order`, `SettleAll()`. 순서 바꾸기(`MoveUp`/`MoveDown`)는 `dungeon-operation.md`에서 더한다.
- `SettleAll()`: 모든 던전의 처리할 시간들을 **시각 순서, 같은 시각이면 우선순위 순서**로 한 시간씩 정산한다. 던전 하나가 못 내면 그 던전만 휴면에 들고 나머지는 계속 처리한다. 휴면 던전은 건너뛴다.
- 한 번의 `SettleAll()`이 던전별로 처리하는 양은 그 던전의 `lastSettle`부터 최대 24시간이다(기존 규칙).
- 요율은 던전별로 `Add` 때 정하고, 바뀌면 `SetRates(key, ...)`(정산이 끝난 직후에만 부른다)로 바꾼다. `dungeon-operation.md`의 에디터 저장이 쓴다.
- 던전이 하나일 때 `SettleAll()`은 `DungeonOperation.Settle()`과 같은 잔액 변화와 휴면 시각을 낸다(§5 조건 3).

### 4.2 시뮬레이터: 다중 던전 봇
공통: `FirstDungeonFactory`의 첫 던전(방 5 등, 건설 Wood 280/Stone 273, 시간당 유지비 Wood 2/Stone 15, Gold 수입 10)을 N개 짓는다. 던전은 모두 같은 구성이다(§8 Q3). 우선순위 = 지은 순서. 구매 규칙 1~4(`TryOptimalPurchases`/`TryUpgradeTowardDungeon`)는 목표 비용을 인자로 받는 메서드로 빼서 기존 봇과 새 봇이 같이 쓴다. 기존 봇의 결과는 한 칸도 바뀌지 않아야 한다(§5 조건 4).
- **최적 다중 봇**(`MultiOptimal`, 매 분 행동): k번째 던전을 규칙 1~4로 완성하면 바로 다음 던전으로 넘어간다. 매 행동마다 `village.Collect()` → `SettleAll()` → 휴면 던전이 있으면 우선순위 순으로 `Resume` 시도 → 구매. N번째 던전을 완성하면 종료한다. 기록: 던전별 완성 시각.
- **방치 다중 봇**(`MultiIdle`, 24시간마다 접속): 접속할 때 위와 같은 정산·재개를 하고, 아직 N개가 안 됐으면 규칙 1~4로 다음 던전 건설을 노리며 한 번의 접속에서 살 수 있는 만큼 모두 산다(한 번에 던전 둘이 가능하면 둘 다). N개를 채우면 이후 접속마다 마을을 `BuyEverything`한다(기존 방치 봇과 같음). 시뮬레이션 길이 `MultiSimulationHorizonHours` = 168시간 [임시](§8 Q4).
- 기록(봇 실행마다): 던전별 완성 시각, 던전별 휴면 비율(그 던전 완성 시각~종료), 전체 휴면 비율(휴면 시간 합 / 던전별 운영 시간 합), 소비 비율(기존 정의), 보존 법칙 결과, 교착 여부, 종료 시점 Gold.
- `RunMulti(kind, n)` → `MultiBotRun`. 기존 `Run/RunAll/Judge`는 시그니처와 동작을 바꾸지 않는다.

### 4.3 리포트(측정, INFO)
`BuildMultiReport()`: N = 1..5 각각에 대해 두 봇의 던전별 완성 시각, 전체 휴면 비율, 소비 비율을 CSV로 낸다(기존 `BuildReport`와 같은 형식, 판정 없음 `INFO`). 사람은 이 표를 보고 Q1, Q2를 정한다. 시험 출력으로 볼 수 있어야 한다.

### 4.4 판정 (사람이 Q1, Q2를 정한 뒤, 단계 ③)
- `EconomyTable.MaxDungeons`(정수 [임시])를 더한다.
- `ECONOMY.md` §5에 사람이 넣은 다중 던전 허용 범위를 상수로 옮기고(`EconomyTable`의 허용 범위 구역) `JudgeMulti`가 판정한다. **`ECONOMY.md`는 사람이 고친다**(에이전트는 허용 범위를 고치지 않는다). 제안 형식(값은 측정 뒤 사람이 정함):
  1. 최적 다중 봇: N = `MaxDungeons`번째 던전 완성이 게임 시간 [  ]시간 이내(하한도 둘지는 사람이 결정)
  2. 방치 다중 봇: 전체 휴면 비율 [  ]% 미만(기존 방치 기준 20%를 그대로 쓰는 것이 출발점)
  3. 두 봇 소비 비율 0.3 이상(기존 기준 재사용)
- 측정값이 범위를 못 맞추면 수치 조정이 필요하다. 어느 수치를 어떻게 바꿀지는 사람이 정하고 에이전트는 `docs/PROPOSALS.md`에 후보와 영향만 쓴다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 통과(기존 870 + 새 시험) | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 885개 이상 |
| 2 | `DungeonOperation.Settle()`을 `TrySettleHour()` 반복으로 바꾼 뒤에도 기존 `DungeonOperation` 시험이 기대값 변경 없이 통과 | 1과 같음 | 통과 |
| 3 | 던전 1개일 때 `SettleAll()`과 `Settle()`이 같은 잔액 변화와 휴면 시각을 낸다(여러 입력: 충분, 부족, 24시간 초과 경과) | 1과 같음(`DungeonOperationsTests`) | 통과 |
| 4 | 기존 3봇의 `BotRun` 값(완성 시각, 휴면/소비 비율, 건물 레벨, 곡선)이 구매 규칙 리팩터 전후로 같다. 기존 `RealSimulation_AllJudgedChecksPass`와 `Report` 시험이 기대값 변경 없이 통과 | 1과 같음 | 통과 |
| 5 | 우선순위 시간 번갈아 정산: 같은 자원을 두 던전이 다투면 앞 순서가 먼저 받고 뒤가 먼저 휴면하며, 한 던전이 24시간을 독점하지 않는다. 더 싼 뒤쪽 던전은 계속 운영된다 | 1과 같음 | 통과 |
| 6 | 보존 법칙(`VerifyConservation`), 음수 없음, 결정성(같은 입력 두 번 실행 결과 동일), 역행 시계에서 정산 0이 다중 던전에서도 성립 | 1과 같음 | 통과 |
| 7 | 다중 던전 봇: N=1일 때 `MultiOptimal`의 완성 시각이 기존 최적 봇의 `CompletedAtMinute`와 같고, `MultiIdle`의 첫 던전 완성 시각이 기존 방치 봇과 같다 | 1과 같음 | 통과 |
| 8 | 다중 던전 봇 N=1..5가 보존 법칙을 지키고 교착 없이 끝난다. 결과는 결정적이다 | 1과 같음 | 통과 |
| 9 | 측정 리포트가 N=1..5 × 두 봇의 던전별 완성 시각, 휴면 비율, 소비 비율을 모두 출력한다 | 1과 같음(`Report` 시험 출력) | 통과, 출력에 열 이름 존재 |
| 10 | Unity EditMode 통과(Core 시험이 Unity에서도 컴파일되고 돈다) | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 |
| 11 | Core 순수성: `Core/`에 `UnityEngine`, `DateTime.Now/UtcNow`, `System.Random` 없음 | 기존 순수성 점검 | 0건 |
| 12 | Village가 Dungeon을 참조하지 않음 | `Get-ChildItem Assets/Scripts/Core/Village -Recurse -Filter *.cs \| Select-String 'DBV.Core.Dungeon'` | 0건 |
| 13 | (단계 ③, 사람 결정 뒤) `MaxDungeons`와 다중 허용 범위 판정이 실제 시뮬레이션에서 통과 | 1과 같음(`RealMultiSimulation_AllJudgedChecksPass`) | 통과 |
| 14 | 사람 점검: 측정 리포트를 보고 Q1, Q2 결정 | 수동 | 사람이 결정을 기록 |

## 6. 검증 데이터
- **손계산 골든(`DungeonOperations`)**: 요율 유지비 Wood 2/Stone 15, 수입 Gold 10인 던전 둘(A, B, 우선순위 A→B)을 두고 잔액 Stone을 15×k시간분보다 약간 적게 주면 B가 먼저 휴면하는 경우, A와 B의 요율이 달라(B가 더 싸서) A만 휴면하고 B가 계속되는 경우, 24시간을 넘겨 경과했을 때 초과분이 버려지는 경우. 값은 시험 작성 때 손으로 계산해 고정한다.
- **불변식**: ECONOMY §4 1(음수 없음), 2(보존), 3(결정성), 5(상한, 역행 시계 0).
- **기준점**: 던전 1개일 때 기존 시뮬레이터 결과(최적 완성 시각, 방치 휴면 비율)와의 일치(조건 4, 7).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 던전 개수 한도 | 측정 뒤 사람이 결정(§8 Q1) | `EconomyTable.MaxDungeons`(③에서 추가) |
| 다중 허용 범위 | 측정 뒤 사람이 결정(§8 Q2) | `ECONOMY.md` §5 → `EconomyTable` 허용 범위 구역 |
| 다중 시뮬레이션 길이 | 168시간 | `EconomyTable.MultiSimulationHorizonHours` |
| 측정 N 범위 | 1..5 | 리포트 상수 |
| 모든 던전의 구성 | 첫 던전과 같음 | `FirstDungeonFactory` |

## 8. Open Questions
> 2026-12-11 사람이 결정했다. Q1 = 한도 3개, Q2 = `ECONOMY.md` §5(최적 2×N~6×N시간, 방치 휴면 20% 미만, 소비 비율은 INFO), Q3, Q4 = 권장안(첫 던전 구성, 168시간). 남은 항목 없음.
- [x] **Q1. 던전 개수 한도.** ②의 측정 리포트(N=1..5)를 보고 정한다. 판단 기준 후보: 방치 봇의 휴면 비율이 허용 범위를 넘기 시작하는 N, N번째 던전 완성에 걸리는 시간. 한도가 없으면 던전을 늘리는 것이 곧 싱크가 되어 보류 중인 확장 싱크 설계와 겹친다.
- [x] **Q2. 다중 던전 허용 범위.** ②의 측정값을 보고 사람이 `ECONOMY.md` §5에 적는다(§4.4 제안 형식). 에이전트는 허용 범위를 고치지 않는다.
- [x] **Q3. 모든 던전을 첫 던전과 같은 구성으로 가정해도 되는가.** 권장: 예(단순하고 결정적). 실제 플레이어는 크기와 요소가 제각각이라 한 던전의 유지비는 더 크거나 작을 수 있다. 측정은 "첫 던전 N개" 기준이다.
- [x] **Q4. 다중 시뮬레이션 길이.** 권장: 168시간(방치 봇이 7번 접속). 기존 72시간으로는 N=5 건설이 끝나기 전에 끝날 수 있다.

## 9. 제약
- Core는 UnityEngine 참조 금지, `IClock` 주입, 새 패키지 금지, 결정성.
- `Core/Village`는 `Core/Dungeon`을 참조하지 않는다. 시뮬레이터(`Core/Simulation`)는 둘 다 알아도 된다(기존과 같음).
- 기존 시험 기대값과 기존 3봇의 결과를 바꾸지 않는다. `ECONOMY.md`와 허용 범위, 경제 수치(`EconomyTable`의 생산, 비용, 유지비, 수입 표)를 에이전트가 바꾸지 않는다. 새 상수(`MaxDungeons`, 다중 허용 범위)는 사람이 정한 뒤에만 넣는다.
- 새 화면이 없으므로 `UiText`, `ArtManifest`는 관여하지 않는다.

## 10. 단계와 구현 상태
| 단계 | 내용 | 점검 |
|---|---|---|
| ① | Core: `TrySettleHour`, `DungeonOperations` + 시험 | 조건 1~3, 5, 6, 10~12 |
| ② | 시뮬레이터: 구매 규칙 리팩터, 다중 던전 봇 2종, 측정 리포트(INFO) | 조건 1, 4, 7~9, 11, 12 |
| 사람 | 측정 리포트를 읽고 Q1(개수 한도)과 Q2(허용 범위)를 정하고 `ECONOMY.md` §5를 고친다. 범위를 못 맞추면 수치 조정도 사람이 결정 | 조건 14 |
| ③ | `MaxDungeons`와 다중 허용 범위 판정 추가(`JudgeMulti`) | 조건 13 |

- 구현 커밋: (구현 후 기록)
