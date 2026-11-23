# M4 Unity 뷰 — 구현 명세

> 상태: 구현됨(수동 플레이 점검 조건 11 제외) · 마지막 업데이트: 2026-11-20
> 이 명세를 기준으로 `/goal`이 구현하고 검증한다. 승인 전에는 루프에 넘기지 않는다.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정 없음. 카메라/이동/검증 범위는 2026-11-19 대화에서 확정, 수치는 [임시]로 격리 (§7, §8)
- [x] (b) 완료 조건이 명령 출력으로 판정된다. 사람이 눈으로 보는 항목은 §5-11 수동 점검표로 분리하고 루프 판정에서 뺀다
- [x] (c) 검증 데이터(솔버 샘플 재사용, 콘텐츠 던전 조건, 불변식)가 정의돼 있다 (§6)

→ **루프에 넘기기 전에 §8의 사람 선행 작업 4개가 끝나 있어야 한다**(asmdef 3개는 `deny` 규칙 때문에 루프가 만들 수 없다).
→ 기본 모델 Sonnet 5.5. Core(세션, 모션)는 규칙이 닫혀 있고 솔버 샘플로 대조되므로 승격 불필요. 뷰는 양이 많아도 판단이 적다.

## 1. 목적
M1~M3로 만든 Core 위에 Unity 뷰를 얹어 **던전 1개를 플레이스홀더(프리미티브)로 직접 플레이**할 수 있게 한다(`GDD.md` §8 M4). 규칙은 Core에 그대로 두고 Unity는 그리기, 입력, 카메라만 맡는다. 솔버가 해결 가능이라고 판정한 던전은 실시간 이동으로도 깰 수 있어야 한다.

## 2. 범위
- **포함**
  - Core: 공개 플레이 세션 `DungeonSession`(솔버와 같은 규칙 한 곳을 공유), 실시간 이동을 칸 규칙에 잇는 `PlayerMotion`(정수 틱 기반).
  - Unity(`DBV.Unity`): 부트스트랩, 방/엔티티 플레이스홀더 뷰, 플레이어, 쿼터뷰 고정 카메라(방 단위), 벽 가림 처리, 입력, 최소 HUD, `ArtManifest`.
  - 콘텐츠: 플레이용 던전 1개(`first_dungeon.json`).
  - 테스트: Core NUnit, Unity EditMode, Unity PlayMode(굵은 시나리오).
- **범위 밖**: 적 AI/체력/공격(적은 솔버 규칙대로 닿으면 처치되는 정지 장애물), 마을 화면, 던전 에디터(M5), 저장/불러오기, 사운드, 애니메이션 아트, 모바일 입력, 던전 목록 UI, 되돌리기(undo), 갈고리/색깔 문, 새 패키지, `Packages/manifest.json` 수정.

## 3. 기준 문서
- `design/GDD.md` §4(카메라), §5(전투 [확정]: 실시간. M4는 퍼즐 레이어만), §8 M4
- `specs/_archive/m2-solver.md` §4(이동 규칙의 단일 정의), `specs/DUNGEON_SCHEMA.md` §1, §3
- `CLAUDE.md` Architecture rules 1, 2, 5, Unity C# pitfalls
- `decisions.md` 2026-11-19 M4 항목(승인 후 추가): 쿼터뷰, 실시간 이동 + 칸 규칙, 검증 범위

## 4. 규칙과 모델

### 4.1 Core: `DungeonSession` (`Assets/Scripts/Core/Dungeon/Play/`, 네임스페이스 `DBV.Core.Dungeon.Play`)
솔버의 `PuzzleModel`(internal)을 그대로 감싼다. **이동 규칙을 새로 쓰지 않는다.**
- 생성: `DungeonSession.Create(DungeonData d)` → `SessionCreateResult { Session, Error }`. `Validator`를 통과하지 못하면 `InvalidInput`, `hook_point` 등 미지원 엔티티가 있으면 `UnsupportedEntity`로 실패한다(예외 없음).
- 읽기 전용 상태: `RoomId`, `X`, `Y`, `SmallKeys`, `HasBossKey`, `HasBomb`, `IsCleared`, `MoveCount`, `IsEntityGone(entityId)`, `IsDoorOpen(entityId)`(`door_locked`, `door_switch`), `BlockPosition(entityId)`(방 id와 칸).
- `MoveResult TryMove(MoveDirection dir)`:
  - `Moved`(bool). 막히면 상태가 바뀌지 않는다.
  - `Entered`: 이동으로 들어간 칸(링크 끝점이면 링크 **발동 전** 칸). `Arrived`: 최종 칸(링크가 발동했으면 반대편, 아니면 `Entered`와 같음). 뷰가 링크 끝점까지 걸어간 뒤 방을 전환하는 연출에 쓴다.
  - `Events`: 순서가 있는 목록. 종류 `EntityGone`(열쇠/폭탄 줍기, 문 열림, 벽 부서짐, 적 처치), `SwitchPressed`, `DoorOpened`(스위치로 열린 문), `BlockPushed`(블록 id, 이전/이후 칸), `Teleported`, `Cleared`.
- `Restart()`: 시작 상태로 되돌린다(`MoveCount` 0).
- 결정적이며 `IClock`/`IRandom`/시간을 쓰지 않는다.

### 4.2 Core: `PlayerMotion` (같은 폴더)
실시간 이동을 **칸 규칙 호출**로 바꾸는 정수 상태기계. 시간 단위는 "틱"이고 틱 길이는 Core가 모른다(뷰가 고정 간격으로 호출).
- 상수 `TicksPerCell`(칸 하나를 가는 틱 수, [임시] 10). 부동소수 없음.
- 상태: `Idle`(칸 중앙) 또는 `Moving`(방향, 진행 틱 `0..TicksPerCell`). 바라보는 방향 `Facing`.
- `Tick(MoveDirection? held)`:
  1. `Idle`이고 `held`가 있으면 `session.TryMove(held)`를 **그 틱에** 호출한다. 이동이 허락되면 `Moving(held, 0)`이 되고(세션 상태는 이 시점에 확정), 막히면 `Facing`만 바꾸고 `Idle` 유지(`Bumped` 이벤트).
  2. `Moving`이면 진행 틱을 1 올린다. `TicksPerCell`에 닿으면 **도착**: 모션이 `MotionEvent.Arrived`(해당 이동의 `MoveResult` 포함)를 낸다. 같은 틱에 `held`가 있으면 곧바로 다음 이동을 시도한다(키를 계속 누르면 멈춤 없이 이어진다).
  3. 이동 중에는 방향을 바꿀 수 없다(다음 칸 중앙에서만 전환). 반대 방향 입력도 도착 후 처리.
- 뷰용 읽기: `VisualCell`(진행 중이면 출발 칸), `Direction`, `ProgressNumerator/TicksPerCell`(0~1 보간 비율). 시각 위치 = `VisualCell + 방향 × 비율`. 링크 칸으로 들어가는 이동은 `Entered`까지 걸어가고, **도착 틱에** `Arrived` 칸으로 컷 전환한다.
- 세션의 부수 효과(줍기, 문 열림)는 세션 호출 시점에 확정되지만, **뷰의 시각 반영은 `Arrived` 이벤트 때** 한다(칸에 닿기 전에 열쇠가 사라지지 않게).
- 같은 입력열(틱별 `held`)은 항상 같은 결과(결정적).

### 4.3 Unity 뷰 (`Assets/Scripts/Unity/`, asmdef `DBV.Unity`)
Unity 쪽은 규칙을 갖지 않는다. 막히는지, 줍는지, 열리는지는 전부 `DungeonSession`이 답한다.
- **`PlayBootstrap`**(MonoBehaviour): `[SerializeField] TextAsset _dungeon`. `Awake`에서 `DungeonLoader`로 읽고 `DungeonSession.Create`. 실패하면 화면 대신 로그 오류. `FixedUpdate`마다 `PlayerMotion.Tick` 1회(입력은 `IPlayerInput`에서 읽음). `bool AutoTick`(기본 true)을 끄고 `Tick()`을 직접 부를 수 있다(테스트용).
- **`IPlayerInput`**: `MoveDirection? Held`, `bool RestartPressed`. 실제 구현은 Input System 코드 정의 `InputAction`(WASD/방향키/게임패드 스틱, `R` 재시작). 쿼터뷰에 맞춰 키를 45° 돌려 배치(2026-11-23): W=동(우상단), D=남(우하단), S=서(좌하단), A=북(좌상단). 기존 `InputSystem_Actions.inputactions` 에셋은 수정하지 않는다. 테스트는 가짜 구현을 쓴다. 동시에 여러 방향이면 가장 최근에 누른 것.
- **`RoomView`**: 현재 방의 타일(`#`, `.`, `~`)과 엔티티를 프리미티브로 만든다. 방을 바꾸면 이전 방 오브젝트를 파괴하고 새로 만든다(방은 최대 16×12라 풀링 불필요). 엔티티 상태 변화(사라짐, 문 열림, 블록 이동)는 `Arrived` 이벤트 때 반영한다. 바닥 칸은 타일 오브젝트 1개씩(최대 192개).
- **`QuarterViewCamera`**: 방 단위 고정. 직교, 피치와 요(yaw)는 상수. 방이 바뀌면 컷 전환(즉시)으로 방 전체가 화면에 들어오게 위치/직교 크기를 계산한다. 계산은 순수 함수 `Frame(roomW, roomH)` → (위치, 회전, 직교 크기)로 분리해 EditMode에서 테스트한다.
- **벽 가림**: 카메라에 **가까운 두 변**의 벽(아래쪽 행 `y == h-1`, 왼쪽 열 `x == 0`)은 낮게(`LowWallHeight`), 나머지 벽은 보통 높이. 순수 함수 `WallHeight(x, y, w, h)`로 분리해 테스트한다. 타일 좌표 `(x, y)` → 월드 `(x, 0, -y)`.
- **`ArtManifest`**: 시각 요소는 문자열 ID로만 참조한다(`tile.floor`, `tile.wall`, `tile.pit`, `entity.key_small`, `entity.key_boss`, `entity.door_locked`, `entity.switch`, `entity.door_switch`, `entity.push_block`, `entity.bomb_wall`, `entity.item_bomb`, `entity.hook_point`, `entity.enemy_basic`, `entity.boss`, `marker.goal`, `marker.start`, `player`). 각 ID는 플레이스홀더 규격(프리미티브 종류, 색, 크기) 한 개로 정의된다. `GameObject.CreatePrimitive`는 `ArtManifest`에서만 호출한다. ID마다 `ASSET_REQUESTS.md`에 항목을 쓴다(우선순위 낮음, 이 마일스톤은 `blocked: art`로 막지 않는다).
- **HUD**: 소형 열쇠 수, 보스 열쇠/폭탄 보유, 이동 횟수, 클리어 표시, 재시작 안내. 플레이스홀더(기존 `com.unity.ugui` 사용 가능, 새 패키지 금지). 프레임당 불필요한 문자열 생성을 피한다(값이 바뀔 때만 갱신).
- **재시작**: `R`로 `session.Restart()` + 뷰 재구성.
- 던전 파일은 신뢰하지 않는 입력이다: `Loader`가 읽기 오류를 반환하면 뷰는 만들지 않는다.

### 4.4 콘텐츠: `Assets/Content/Dungeons/first_dungeon.json`
손으로 짠 플레이용 던전. 조건: 방 3개 이상, `key_small`+`door_locked`, `switch`+`door_switch`, `push_block`, `item_bomb`+`bomb_wall`, `oneWay` 링크(낙하) 1개 이상, `enemy_basic` 1개 이상, `boss`를 목표로 하는 `goal.type == boss`, `DungeonLoader` 통과, 솔버 `Solvable`, 최단 경로 `[임시]` 30칸 이상. 솔버 최단 경로 길이를 골든으로 못 박지 않는다(이 던전은 콘텐츠라 사람이 고칠 수 있다).

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | 전체 Core 테스트 통과 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 350개 이상(기존 320 + 신규) |
| 2 | **세션-솔버 일치**: `Solvable` 솔버 샘플 전부와 `first_dungeon`의 솔버 경로를 `DungeonSession`에 재생하면 모든 `TryMove`가 `Moved`이고, 경로 마지막에 `IsCleared`, `MoveCount`가 경로 길이와 같다 | 위와 같음 | 통과 |
| 3 | **세션-솔버 막힘 일치**: 모든 솔버 샘플에서 같은 고정 이동열(결정적 의사 난수 열, 테스트 안의 LCG)을 세션과 솔버 규칙에 넣으면 `Moved` 여부가 매 단계 같다 | 위와 같음 | 통과 |
| 4 | 세션 단위 테스트: 열쇠/문/스위치/블록/폭탄/적/보스/링크/낙하 각각의 `Events`와 `Entered`/`Arrived`, `Restart`, 잘못된 입력과 미지원 엔티티 거부 | 위와 같음 | 통과 |
| 5 | `PlayerMotion` 테스트: 한 칸 이동 틱 수 = `TicksPerCell`, 계속 누르면 멈춤 없이 이어짐, 이동 중 방향 전환 불가, 막힌 방향은 `Bumped`와 `Facing`만 변함, 같은 입력열 → 같은 결과, **솔버 경로를 "계속 누름" 입력열로 바꿔 재생해도 `IsCleared`** | 위와 같음 | 통과 |
| 6 | 콘텐츠: `first_dungeon.json`이 §4.4 조건 전부 충족 | 위와 같음 | 통과 |
| 7 | Core 순수성(UnityEngine/DateTime/System.Random 없음) | `Get-ChildItem Assets/Scripts/Core -Recurse -Filter *.cs \| Select-String -Pattern '^\s*[^/\s].*(UnityEngine\|DateTime\.(Now\|UtcNow)\|System\.Random)'` | 출력 없음 |
| 8 | Unity 쪽에 규칙/솔버가 없다, 프리미티브 생성은 `ArtManifest`에서만 | `Get-ChildItem Assets/Scripts/Unity -Recurse -Filter *.cs \| Select-String -Pattern 'DungeonSolver\|PuzzleModel'` 와 `... \| Where-Object { $_.Path -notlike '*ArtManifest*' } \| Select-String -Pattern 'CreatePrimitive'` (후자는 파일 목록을 먼저 거른 뒤 검색) | 둘 다 출력 없음 |
| 9 | Unity EditMode 통과: 카메라 `Frame`, `WallHeight`, `ArtManifest` 완전성(`EntityType` 값 전부와 타일 문자 전부에 ID가 있고, 모든 ID가 규격을 가짐), 기존 Core 테스트 | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 (10/11/198은 "실행 못 함" 보고) |
| 10 | Unity PlayMode 통과(§6 시나리오 5개) | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0 (10/11/198은 "실행 못 함" 보고) |
| 11 | 수동 플레이 점검표(§6) | 사람이 직접(루프 판정 대상 아님) | 종료 보고에는 "사람 확인 필요"로 적는다 |

## 6. 검증 데이터
- **솔버 샘플 재사용**: `Assets/Tests/Core/Samples/solver/manifest.json`의 `solvable` 샘플 전부(기대 경로 길이는 솔버가 계산한 값과 비교하지 않고, 재생해서 클리어되는지만 본다). `first_dungeon.json`은 `Assets/Content/Dungeons/`에서 읽는다.
- **불변식**
  1. 세션과 솔버는 같은 `PuzzleModel` 규칙을 쓴다(조건 2, 3이 보호).
  2. 같은 틱 입력열이면 같은 세션 상태와 같은 모션 결과.
  3. 뷰는 세션 상태의 함수다: 세션 상태가 같으면 뷰 구성도 같다(PlayMode 시나리오 5에서 재시작 후 오브젝트 수가 초기와 같음으로 확인).
- **PlayMode 굵은 시나리오**(전부 `AutoTick=false`, 가짜 입력, `Tick()` 직접 호출. 프레임 대기와 실제 키 입력 없음):
  1. 부트스트랩이 `first_dungeon`을 읽고 시작 방의 타일 수와 엔티티 수에 맞게 오브젝트를 만들고 플레이어가 시작 칸에 있다.
  2. 솔버 경로를 "계속 누름" 입력열로 재생하면 클리어 표시가 켜지고 `IsCleared`다.
  3. 막힌 방향(벽)으로 입력해도 플레이어 위치가 변하지 않는다.
  4. 링크로 방이 바뀌면 이전 방 오브젝트가 사라지고 카메라가 새 방의 `Frame` 값으로 바뀐다.
  5. `Restart` 후 플레이어가 시작 칸, 오브젝트 수가 초기와 같다.
- **수동 플레이 점검표**(사람, 5분): (1) 메뉴 `DBV/Create Play Scene` 실행 후 씬 재생, (2) WASD로 이동하고 벽에서 멈춤, (3) 열쇠 → 문, (4) 블록 밀기, (5) 방 이동 때 카메라 컷, (6) 가까운 벽이 시야를 가리지 않음, (7) 보스 처치 후 목표 도달 시 클리어 표시, (8) `R` 재시작, (9) 이동이 부드러운지/조작감, (10) 쿼터뷰가 보기 좋은지(각도 조정 필요 여부).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 칸당 이동 틱 수 | 10 (FixedUpdate 0.02초 기준 칸당 0.2초) | `PlayerMotion.TicksPerCell` |
| 카메라 피치/요/투영 | 35° / 45° / 직교 | `QuarterViewCamera` 상수 |
| 방 여백(직교 크기 계산) | 1칸 | `QuarterViewCamera` 상수 |
| 낮은 벽 높이/보통 벽 높이 | 0.25 / 1.0 | `WallHeight` 상수 |
| 방 전환 연출 | 즉시 컷 | `PlayBootstrap` |
| 플레이스홀더 모양/색 | 프리미티브와 단색 | `ArtManifest` 한 곳 |
| 콘텐츠 던전 최소 최단 경로 | 30칸 | 테스트 상수 |
| 틱 간 시각 보간 | 없음(FixedUpdate 단계로 표시) | 필요하면 조작감 점검 후 별도 결정 |

## 8. Open Questions / 사람 선행 작업
Open Questions: (없음)

**사람 선행 작업**(대화 모드에서 이 명세 승인 후 처리, 이것이 끝나야 루프를 시작한다):
- [x] A1. `Assets/Scripts/Unity/DBV.Unity.asmdef`(참조: `DBV.Core`, `Unity.InputSystem`, `Unity.ugui`/`UnityEngine.UI`, `Unity.Nuget.Newtonsoft-Json` 필요 시)
- [x] A2. `Assets/Tests/Unity/EditMode/DBV.Unity.EditTests.asmdef`(Editor 전용, 기존 Core 테스트 asmdef와 같은 형식)
- [x] A3. `Assets/Tests/Unity/PlayMode/DBV.Unity.PlayTests.asmdef`(`includePlatforms: []`, 모든 플랫폼. Editor 전용이면 PlayMode가 테스트를 찾지 못한다: P-M4-1)
- [x] A4. `design/GDD.md` §4와 §9-6을 "쿼터뷰 [확정]"으로 갱신(사람 소유 문서라 초안을 보여주고 승인 후), `decisions.md` ADR 1건
- 씬 파일은 YAML을 직접 쓰지 않는다. `Assets/Editor/PlaySceneMenu.cs`(메뉴 `DBV/Create Play Scene`, 빈 오브젝트 + `PlayBootstrap` + 던전 `TextAsset` 지정 후 `Assets/Scenes/PlayScene.unity` 저장)는 루프가 작성하고, 씬 생성은 사람이 수동 점검 때 한 번 실행한다. PlayMode 테스트는 이 씬에 의존하지 않고 코드로 오브젝트를 만든다.

## 9. 제약
- Core는 UnityEngine 참조 금지, 새 패키지 금지, `Packages/manifest.json`/`ProjectSettings`/`*.asmdef`/`scripts/`/`*.csproj` 수정 금지, 씬/프리팹 YAML 직접 편집 금지, `.meta`는 Unity가 만든 것을 에셋과 함께 커밋.
- Core 규칙(이동, 열쇠, 문, 블록 등)을 Unity 쪽에 복제하지 않는다. 세션 규칙은 `PuzzleModel` 한 곳.
- 아트는 플레이스홀더만. 이미지/모델/오디오를 만들거나 받지 않는다.
- Unity C# 함정 규칙(`Update`에서 `Find`/`GetComponent` 금지, 이벤트 `-=` 후 `+=`, `obj != null` 검사, `[SerializeField] private`)을 지킨다.
- 반복 순서 권장: Core 세션/모션(dotnet으로 빠르게) → 콘텐츠 → Unity 뷰 → Unity 테스트. `test-unity.ps1`은 분 단위로 걸리므로 Unity 코드를 건드린 반복에서만 돌리고, 마지막 반복에서는 EditMode와 PlayMode 둘 다 돌린다. Unity 컴파일 오류는 dotnet으로 잡히지 않는다.
- 기대값을 구현에 맞춰 바꾸지 않는다. 명세가 틀렸다고 판단되면 `docs/PROPOSALS.md`에 쓰고 멈춘다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `5c8d46f`(Core 세션/모션/콘텐츠), `66a0165`(Unity 뷰/테스트), `0a4e1fd`(docs). 조건 11(수동 플레이 점검)은 사람 확인 대기.
- `/goal` 프롬프트: `docs/LOOPS.md`의 "M4 Unity 뷰"(승인 후 추가). 상한과 마감은 `LOOPS.md` 형식을 따른다. 종료 시 `end-of-day`를 루프 모드로 실행한다.
