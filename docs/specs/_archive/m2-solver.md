# M2 솔버 — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-11-23
> 이 명세를 기준으로 `/goal`이 구현하고 검증한다.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정 없음, 규칙은 §4에 닫혀 있고 수치는 [임시]로 격리 (§7, §8)
- [x] (b) 완료 조건이 명령 출력으로 판정된다 (§5)
- [x] (c) 샘플 목록과 골든 값이 정의돼 있다 (§6)

→ **루프에 넘길 수 있음** (선행: M1 구현 완료. `ItemBomb`과 `DungeonLoader`가 필요)
→ 판단이 많은 정확성 핵심 작업이라 **Opus로 시작하는 것을 추천**(CLAUDE.md 승격 기준 a).

## 1. 목적
던전이 클리어 가능한지 판정하는 퍼즐 레이어 솔버를 만든다(`GDD.md` §5, §8 M2). 실시간 플레이와 무관하게 칸 단위 퍼즐 도달 가능성만 검증한다.

## 2. 범위
- **포함**: `DungeonSolver`, `SolverOptions`, `SolveResult`, 샘플 던전 모음과 기대 결과 목록, 테스트.
- **범위 밖**: 적 이동/전투/타이밍, 갈고리와 색깔 문(후속 기믹), 경제, Unity 코드, 사람이 읽기 좋은 경로 출력.

## 3. 기준 문서
- `specs/DUNGEON_SCHEMA.md` §1, §2.3, §3
- `design/GDD.md` §5
- `decisions.md` 2026-11-17 항목(전투/기믹 결정)

## 4. 규칙과 모델
위치: `Assets/Scripts/Core/Dungeon/Solver/`. 좌표는 `tiles[y][x]`, `pos = [x, y]`.

**API** `DungeonSolver.Solve(DungeonData d, SolverOptions o, IClock clock)` → `SolveResult { Status, Path, UnsolvableReason, UnknownReason, StatesExplored }`
- `Status`: `Solvable` / `Unsolvable` / `Unknown`. `Path`는 행동 목록(이동 방향 4종만. 링크 이동은 별도 행동이 아니다).
- 시작 전: 미지원 엔티티(`hook_point`)가 있으면 `Unknown(UnsupportedEntity)`. 입력이 Validator를 통과하지 못하면 `Unknown(InvalidInput)`.

**상태** (방, x, y, 소형 열쇠 개수, 보스 열쇠 보유, 폭탄 보유, 엔티티별 해제 비트(주운 열쇠/아이템, 연 문, 부순 벽, 처치한 적, 누른 스위치), 블록별 현재 위치)

**탐색**
- 한 번의 행동 = 비용 1(이동 방향 4종. 링크 칸에 들어가는 이동은 도착까지 포함해 한 번). 이웃 순서는 고정: 위(0,-1), 오른쪽(1,0), 아래(0,1), 왼쪽(-1,0).
- 너비 우선 탐색, 방문 상태는 값 동등 비교로 중복 제거(해시 코드의 프로세스별 차이에 결과가 의존하면 안 된다).
- 같은 입력은 같은 상태 수, 같은 경로.

**이동 규칙** (같은 방의 이웃 칸으로 이동할 때, 칸이 범위 안이고 바닥 `.`이어야 한다. `#` 벽과 `~` 구덩이는 통행 불가):
- 칸에 엔티티가 없거나 이미 해제된 엔티티만 있으면 이동한다.
- `key_small`: 밟으면 줍는다(소형 열쇠 +1). `key_boss`: 줍는다(보유). `item_bomb`: 줍는다(폭탄 보유, 소모 없음).
- `switch`: 밟으면 눌린다(영구). 대상 `door_switch`는 이를 가리키는 스위치가 하나라도 눌리면 영구히 열린다. 어떤 스위치도 가리키지 않는 `door_switch`는 항상 닫혀 있다.
- `door_locked`(lock `key_small`): 소형 열쇠가 1개 이상이면 1개 소모하고 문이 영구히 열린 채로 그 칸에 들어간다. 없으면 막힘. (lock `key_boss`: 보스 열쇠 보유 시 열림, 소모 없음.)
- `bomb_wall`: 폭탄을 갖고 있으면 영구히 부서지고 그 칸에 들어간다. 없으면 막힘.
- `enemy_basic`, `boss`: 닿으면 처치되어 사라지고 그 칸에 들어간다.
- `push_block`: 이동 방향으로 한 칸 민다.
  - 민 칸이 범위 안이고 바닥이며, 막는 엔티티(해제되지 않은 모든 엔티티, 다른 블록)가 없고, 링크 끝점/시작/목표 칸이 아니어야 한다. 조건이 안 맞으면 이동 불가.
  - 당길 수 없고 방을 넘을 수 없다.
- **링크**: 링크 끝점 칸에 **들어가면 자동으로** 반대편 끝점으로 이동한다(한 번의 행동, 비용 1. 문으로 들어가면 방이 전환되고 낙하 칸을 밟으면 떨어지는 실제 게임과 같다). 기본 양방향이고, `oneWay` 링크는 `from` 칸에서만 발동하며 `to` 칸에 들어가도 발동하지 않는다. 방이 인접할 필요는 없다.
  - 도착 칸에서는 다시 발동하지 않는다. 그 칸을 벗어났다가 다시 들어가야 발동한다. 시작 칸이 끝점이어도 시작 때는 발동하지 않는다.
  - 낙하는 별도 기믹이 아니라 바닥 `.` 칸에 얹은 `oneWay` 링크다(구덩이 `~`는 그대로 통행 불가).
  - 한 칸이 둘 이상의 링크 `from`(또는 양방향 끝점)이면 `links` 순서의 첫 링크가 발동한다. 이 경우를 샘플로 만들지 않는다. 도착 칸이 막혀 있으면(미해제 문, 벽, 블록, 적 등) 이동 불가. 도착 칸의 줍기/스위치 효과는 정상 적용.
- 시작 칸의 엔티티 효과도 시작 때 적용한다.

**목표** 플레이어가 `goal.pos`에 서면 클리어. `goal.type`이 `boss`이면 모든 `boss` 엔티티가 처치돼 있어야 한다.

**Unsolvable 사유**(거친 2종) 문, 블록, 부서지는 벽, 적을 모두 통과 가능한 바닥으로 바꾼 완화 문제에서도 목표에 못 가면 `UnreachableGoal`, 그 외는 `PuzzleDeadlock`.

**한도** `SolverOptions.MaxStates`(기본 1,000,000), `TimeLimit`(기본 5초, `IClock`, 128번째 상태마다 검사). 초과하면 `Unknown(StateLimitExceeded | TimeLimitExceeded)`. **불가능으로 오판하지 않는다.** 판정의 기준은 상태 수 상한(결정적)이고, 시간은 보조다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | 전체 테스트 통과(M1 포함) | `powershell -File scripts/test-core.ps1` | 실패 0 |
| 2 | 샘플 판정이 `manifest.json`의 기대 결과와 100% 일치 | 위와 같음 | 샘플 테스트 전부 통과, 해결 가능 7개 이상(`one_way_fall` 포함), 불가능 7개 이상(`one_way_trap` 포함) |
| 3 | 해결 가능 샘플의 경로 길이가 골든 값(`steps`)과 같다 | 위와 같음 | 통과 |
| 4 | 불가능 샘플의 라벨이 기대 `UnsolvableReason`과 매핑 표대로 일치 | 위와 같음 | 통과 |
| 5 | 상태 상한/시간 상한 초과 시 `Unknown`(`MaxStates`를 작게, 시간은 호출마다 시간이 흐르는 테스트용 시계로) | 위와 같음 | 통과 |
| 6 | 결정성, 경로 재생, 순서 무관 불변식 | 위와 같음 | 통과 |
| 7 | Core가 Unity/시간/난수를 직접 쓰지 않는다 | `Get-ChildItem Assets/Scripts/Core -Recurse -Filter *.cs \| Select-String -Pattern '^\s*[^/\s].*(UnityEngine\|DateTime\.(Now\|UtcNow)\|System\.Random)'` | 출력 없음(`//`, `///` 주석 줄은 패턴이 제외한다) |
| 8 | Unity에서도 통과 | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 (10/11/198은 "실행 못 함" 보고) |

## 6. 검증 데이터
위치 `Assets/Tests/Core/Samples/solver/`, 목록은 `manifest.json`(`file`, `expected`: `solvable|unsolvable|unknown`, `label`, `steps`(해결 가능일 때 최단 행동 수), `options`(선택)). 샘플 던전은 직접 손으로 짜고 `steps`는 사람이 센 값이다.
- **해결 가능** (필수 6개 이상):
  - `basic_key`: 열쇠 1개로 문 1개
  - `two_keys`: 열쇠 2개와 문 2개
  - `switch_door`: 스위치로 여는 문
  - `push_block`: 블록을 밀어서 길 확보
  - `bomb_wall`: 폭탄으로 벽 부수기
  - `multi_room_boss`: 방 3개 이상 + 보스 목표
  - `one_way_fall`: 서로 인접하지 않은 방으로 가는 `oneWay` 링크(낙하)를 밟아야만 목표에 도달. 낙하 칸이 통로 한가운데라 피해서 갈 수 없다
- **해결 불가** (필수 6개 이상, 라벨):
  - `unreachable_goal`: 벽으로 막힘
  - `missing_key`: 문은 있는데 열쇠 없음
  - `key_deadlock`: 열쇠 1개로 문 2개, 먼저 낭비하면 막힘
  - `switch_cycle`: 스위치가 자기를 가두는 문 뒤에 있음
  - `block_deadlock`: 블록이 모서리/통로에 끼임
  - `bomb_missing`: 폭탄벽인데 폭탄 없음
  - `one_way_trap`: 열쇠를 두고 `oneWay`로 낙하해 돌아오지 못해 문을 못 엶
- **판정 불가**: `state_limit`(`options.MaxStates`를 작게). 미지원: `hook_point`가 있는 던전 → `Unknown(UnsupportedEntity)`.
- **매핑 표**: `unreachable_goal` → `UnreachableGoal`, 나머지 불가능 라벨 → `PuzzleDeadlock`.
- **불변식**:
  1. 같은 입력을 두 번 풀면 같은 결과와 같은 경로.
  2. `Solvable`의 경로를 처음부터 재생하면 목표에 도달하고 각 행동이 유효.
  3. 방/엔티티 목록의 순서를 바꿔도 상태와 경로 길이가 같다.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 상태 수 상한 | 1,000,000 | `SolverOptions.DefaultMaxStates` |
| 시간 상한 | 5초 | `SolverOptions.DefaultTimeLimit` |
| 이동/열쇠/스위치/블록 규칙 | §4 | 솔버 규칙 한 곳(상수와 분기 모음) |

## 8. Open Questions
(없음. 갈고리와 색깔 문은 후속 기믹이라 범위 밖이다)

## 9. 제약
- Core는 UnityEngine 참조 금지, 새 패키지 금지, 결정성(`IClock`, 난수 사용 금지).
- 샘플의 기대값을 솔버 출력에 맞춰 바꾸지 않는다(샘플이 틀렸다고 판단되면 사유를 `PROPOSALS.md`에 쓰고 멈춘다).

## 10. 구현 상태와 `/goal`
- 구현 커밋: `27da31b`(퍼즐 솔버). 구현 선택은 `decisions.md` 2026-11-18 항목에서 승인.
- `/goal` 프롬프트: `docs/LOOPS.md`의 "M2 솔버"를 따른다.
