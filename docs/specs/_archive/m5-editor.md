# M5 에디터 — 구현 명세

> 상태: 구현됨, 수동 점검 완료(2026-11-23, 폭탄/폭탄벽/적/보스 포함) · 후속 개선은 `m5-1-editor-ux.md` · 마지막 업데이트: 2026-11-23
> 이 명세를 기준으로 `/goal`이 구현하고 검증한다.
> 2026-11-20 대화에서 확정한 4가지: (1) 클리어 증명은 **입력 리플레이 사이드카**, (2) 건설 비용은 **저장(확정) 시 총액 차감**, (3) 범위는 **Core 편집 모델 + 최소 UI**, (4) 저장 위치는 **로컬 파일(`persistentDataPath`)**. 2026-11-21에 §8의 선택 6개를 모두 정리했다(§7 참고).

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정 없음. 남은 선택은 [임시] 값으로 격리 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5). 사람이 눈으로 보는 항목은 §6 수동 점검표로 분리
- [x] (c) 검증 데이터(불변식, 증명 변조 샘플, 보존 법칙)가 정의돼 있다 (§6)

→ 사람 선행 작업은 없다(기존 asmdef 재사용, 새 패키지 없음). `git status`가 깨끗해야 한다.
→ 기본 모델 Sonnet 5.5. 단 §4.4(저장 게이트와 보존 법칙)는 조건 (a)(돈이 새거나 복제되면 조용히 틀림)에 해당하므로 **그 부분만 Opus 승격 후보**(CLAUDE.md 승격 기준). 나머지는 규칙이 닫혀 있고 불변식 테스트가 지킨다.

## 1. 목적
플레이어가 **그리드 위에서 던전을 직접 만들고, 직접 깨 보고, 자원을 내고 저장**할 수 있게 한다(`GDD.md` §8 M5, 기둥 1: 만든 던전은 반드시 클리어 가능). 편집 규칙은 Core에 두고 Unity는 포인터 입력, 그리기, 버튼만 맡는다.

## 2. 범위
- **포함**
  - Core(`DBV.Core`, `Core/Dungeon/Edit`): `DungeonEditor`(명령 기반 편집, undo/redo, 솔버 지원 요소만 허용), `EditorToolController`(도구 → 명령 변환, 2단계 클릭), `ClearProof`(+ JSON, 검증기), `DungeonBudget`, `DungeonSaver`(저장 게이트), `IDungeonStorage` + `MemoryDungeonStorage`, 초안 저장(`DungeonDrafts`). `DungeonSession`에 `History` 추가.
  - Unity(`DBV.Unity`, `Scripts/Unity/Edit`): `EditorBootstrap`, 편집 그리드 뷰, 포인터 → 칸 변환, uGUI 팔레트와 상태 패널, 테스트 플레이 연결, `FileDungeonStorage`, `UnityClock`. 메뉴 `DBV/Create Editor Scene`.
  - 테스트: Core NUnit, Unity EditMode, Unity PlayMode(굵은 시나리오).
- **범위 밖**: 방 크기 변경, 던전 이름 입력 UI(Core `SetName`은 만든다), 방 복사/붙여넣기, 다중 선택, 마을 화면과 실제 원장 연결(Unity는 **샌드박스 원장**을 쓴다), 유지비 정산/휴면 연결(비용 패널은 표시만), 공유/import/export(M6), 서버(M7), 새 기믹(갈고리, 색깔 문), 하드 모드 구분(스탯이 없다), 사운드, 모바일 입력, 새 패키지, `Packages/manifest.json`/asmdef/`ProjectSettings` 수정.

## 3. 기준 문서
- `design/GDD.md` §2(기둥 1), §5.1(제작자 직접 클리어), §8 M5, `design/ECONOMY.md` §3(비용 표)
- `specs/DUNGEON_SCHEMA.md` §1, §2(검증), §3(솔버 상태 모델), `specs/_archive/m2-solver.md`(`DungeonSolver`, `Replay`), `specs/_archive/m4-unity-view.md` §4(`DungeonSession`, `PlayBootstrap`, `ArtManifest`)
- `CLAUDE.md` Architecture rules 1~5(Core 순수, Village/Dungeon 상호 비참조, 던전 파일은 신뢰하지 않는 입력, ArtManifest ID)
- `decisions.md`: 승인 후 M5 항목 추가

## 4. 규칙과 모델

### 4.1 Core: `DungeonEditor` (`Assets/Scripts/Core/Dungeon/Edit/`, 네임스페이스 `DBV.Core.Dungeon.Edit`)
작업 중인 `DungeonData` 한 개를 소유한다(깊은 복사본). **어떤 입력에도 예외를 던지지 않는다**(null 문자열, 범위 밖 좌표 포함). 실패한 명령은 상태와 `Revision`을 바꾸지 않는다(원자적). 성공하면 `Revision`이 1 오른다. 단 **값이 바뀌지 않는 명령**(같은 타일 문자 칠하기, 같은 칸으로 엔티티 옮기기, 같은 값의 `SetLinkOneWay`, 같은 이름의 `SetName`)은 성공이지만 상태, `Revision`, undo 기록을 바꾸지 않는다(칠하기를 끌 때 undo 항목이 쌓이지 않게. 2026-11-21 승인).
- 생성: `DungeonEditor.NewDungeon(IRandom rng, string authorId, string authorName)`: 방 `r1`(11×8, 테두리 벽, 안쪽 바닥), `start`=(1,1), `goal`=(9,6) `exit`, 이름 "새 던전", `id` = `"d-"` + 난수 12자리 16진(소문자). `DungeonEditor.FromData(DungeonData)` → `EditorOpenResult { Editor, Error }`: 시작/목표가 null이거나 §4.1 불변(아래)을 만족하지 못하면 실패. 깊은 복사한다.
- 읽기: `Snapshot()`(깊은 복사), `Revision`, `CanUndo`, `CanRedo`.
- 명령은 모두 `EditResult { bool Ok; EditError Error; string NewId }`를 돌려준다.

| 명령 | 규칙 |
|---|---|
| `SetTile(room, x, y, c)` | `c`는 `#` `.` `~`만. 칸에 엔티티가 있거나(시작/목표/링크 끝점이면) 바닥이 아닌 문자로 바꾸면 거부(`Occupied`/`ReservedCell`) |
| `AddRoom(w, h)` | 3≤w≤16, 3≤h≤12(`DungeonLimits`). 테두리 벽 + 안쪽 바닥. id는 `"r"+(기존 r숫자 최댓값+1)`. 30개 초과면 `TooManyRooms`. `NewId`에 새 id. **M5.1**: 슬롯은 마지막 방 오른쪽, 막히면 가장 가까운 빈 슬롯. `AddRoom(w, h, slotX, slotY)`는 지정 슬롯(`Occupied`/`InvalidLayout`) |
| `SetRoomLayout(room, x, y)` | **M5.1**: 방을 빈 슬롯으로 옮김(`Occupied`/`InvalidLayout`/`UnknownRoom`), 같은 슬롯이면 성공 no-op. `RemoveRoom`은 슬롯을 비운다 |
| `RemoveRoom(room)` | 시작이나 목표가 그 방에 있으면 `RoomHasStartOrGoal`. 아니면 그 방의 엔티티(다른 스위치의 `targets`에서도 제거)와 그 방을 가리키는 링크를 함께 제거 |
| `PlaceEntity(room, type, x, y)` | `type`은 `EditorPalette.Allowed`(= `EntityType`에서 `Unknown`과 `HookPoint`를 뺀 것)만. 바닥 칸, 빈 칸(칸당 엔티티 1개), 예약 칸 아님. 방당 100개 한도. id는 `"e"+(기존 e숫자 최댓값+1)`. 기본 params: `door_locked`는 `lock=key_small`, `switch`는 `targets=[]`(초안 상태, 저장은 Validator가 막음). **M5.1**: 스위치/도어는 놓을 때 짝 없는 상대 중 가장 먼저 놓은 1개와 자동으로 1:1 연결(같은 undo 단계, `EditResult.AutoLinkedId`) |
| `MoveEntity(id, room, x, y)` | `PlaceEntity`와 같은 칸 조건 |
| `RemoveEntity(id)` | 다른 스위치 `targets`에서도 그 id를 제거 |
| `SetDoorLock(id, lock)` | `door_locked`에만, 값은 `key_small`/`key_boss` |
| `SetSwitchTargets(id, targets)` | `switch`에만, 각 대상은 존재하는 `door_switch`(다른 방 가능), 중복 거부(`InvalidParam`). 빈 목록은 허용(초안) |
| `SetStart(room, x, y)`, `SetGoal(room, x, y, type)` | 바닥, 엔티티 없음, 예약 칸 아님(자기 자신의 현재 칸으로 옮기는 것은 허용) |
| `AddLink(fromRoom, fx, fy, toRoom, tx, ty, oneWay)` | 두 끝점 모두 바닥, 엔티티 없음, 예약 칸 아님, 서로 다른 칸. `NewId`는 사용하지 않는다(링크는 순서 번호) |
| `RemoveLink(index)`, `SetLinkOneWay(index, bool)` | 범위 밖 index는 `OutOfRange` |
| `SetName(name)` | 공백 제거 후 1~40자, 아니면 `InvalidName` |
| `Undo()`, `Redo()` | 스냅샷 스택(최대 100단계 [임시]). 새 성공 명령은 redo를 비운다. 없으면 `NothingToUndo`/`NothingToRedo` |

**불변(모든 상태에서 성립, 테스트로 보호)**: 시작/목표/링크 끝점 칸은 항상 바닥이고 엔티티가 없으며 서로 겹치지 않는다. 엔티티 id와 방 id는 유일. 칸당 엔티티 1개. 모든 한도 이내. `Start`와 `Goal`은 항상 존재. 허용되지 않은 엔티티 타입은 없다. **어떤 편집 상태도 `DungeonWriter.Write` → `DungeonReader.TryRead`로 왕복된다**(초안 저장의 전제).
- `EditError`: `None, UnknownRoom, UnknownEntity, OutOfRange, TooManyRooms, TooManyEntities, InvalidTile, Occupied, ReservedCell, NotFloor, UnsupportedType, InvalidParam, RoomHasStartOrGoal, InvalidName, NothingToUndo, NothingToRedo, NothingToErase, InvalidDungeon, InvalidLayout`(마지막은 M5.1). 불변에 **M5.1**: 모든 방이 슬롯(`layout`)을 갖고 서로 겹치지 않으며 범위(±64) 안이다.
- 분석(상태를 바꾸지 않음): `Validate()` → 기존 `DungeonValidator` 결과, `Cost()` → 기존 `DungeonCosts.Calculate`, `Solve(SolverOptions, IClock)` → 기존 `DungeonSolver`(참고용, §4.4 게이트와 별개). **규칙을 새로 쓰지 않는다.**

### 4.2 Core: `EditorToolController`
Unity 입력과 편집 명령 사이의 변환을 Core에 두어 dotnet 테스트로 보호한다. 생성: `new EditorToolController(DungeonEditor)`.
- 도구 `ToolSelection { ToolKind Kind; EntityType Entity }`. `ToolKind`: `Floor, Wall, Pit, Entity, Erase, Start, GoalExit, GoalBoss, Link, LinkOneWay, SwitchTargets`.
- `Click(roomId, x, y)` → `EditResult`(+ 상태 `Pending`).
  - `Floor/Wall/Pit`: `SetTile`. `Entity`: `PlaceEntity`. `Start`/`GoalExit`/`GoalBoss`: `SetStart`/`SetGoal`.
  - `Erase`: 그 칸에 엔티티가 있으면 `RemoveEntity`, 없고 링크 끝점이면 그 링크 `RemoveLink`, 둘 다 없으면 `NothingToErase`(성공이 아님, 상태 불변).
  - `Link/LinkOneWay`: 첫 클릭은 `Pending.From`만 저장(상태 변화 없음, `Ok`), 둘째 클릭에서 `AddLink`(`oneWay`는 도구 종류로). 실패하면 `Pending` 유지.
  - `SwitchTargets`: 첫 클릭은 `switch` 칸이어야 하고(아니면 `InvalidParam`) `Pending.Switch` 저장, 이후 클릭은 `door_switch` 칸이면 그 id를 대상 목록에 토글(추가/제거) = `SetSwitchTargets`.
- `Select(...)`, `Cancel()`은 `Pending`을 비운다. 도구를 바꿔도 `Pending`은 비워진다. 상태는 순수 데이터(틱/시간 없음).

### 4.3 Core: 클리어 증명 (`ClearProof`, `ClearProofJson`, `ClearProofVerifier`, `DungeonSession.History`)
제작자가 에디터 안에서 **직접 깬 입력열**을 기록하고, **재생으로 검증**한다. 증명은 저장 때마다 현재 던전에 대해 다시 재생해 판정한다(**던전 해시를 두지 않는다**: 재생이 통과하면 그 던전은 그 입력열로 깰 수 있으므로 증명으로 충분하고, 던전을 고쳐서 입력열이 막히면 자동으로 무효가 된다).
- `DungeonSession.History`: `IReadOnlyList<MoveDirection>`. `Moved == true`였던 `TryMove`만 순서대로 기록. `Restart()`가 비운다. 불변: `History.Count == MoveCount`. (M4 코드 변경은 이것 하나.)
- `ClearProof { int SchemaVersion (=1); string Moves }`: `Moves`는 `U`(위) `R` `D` `L` 문자열(`MoveDirection` 값 순서). 길이 1~20000 [임시].
- `ClearProof.FromSession(DungeonSession)` → `IsCleared`가 아니면 null, 맞으면 `History`를 문자열로. (Unity 테스트 플레이는 이것을 쓰지 않고 `PlayBootstrap.ClearedProof`를 쓴다: 키를 계속 누르면 클리어 이동이 도착하는 같은 틱에 다음 이동이 시작되어 `History` 끝에 군더더기가 붙기 때문이다. 도착 틱에 시작된 이동 수를 빼고 기록을 자른다. 2026-11-21 승인.)
- `ClearProofJson.Write(proof)`, `TryRead(string json, out ClearProof, out ProofReadError)`: **신뢰하지 않는 입력**. 크기 ≤ 64 KB [임시], 표준 JSON만(주석/후행 쉼표/중복 키 거부), 필드는 `schemaVersion`(정수 1), `moves`(문자열)만. 모르는 필드, 형 불일치, `moves`에 `URDL` 외 문자, 빈/초과 길이, 최상위가 객체 아님, 모르는 버전은 거부. 어떤 입력에도 예외 없음.
- `ClearProofVerifier.Verify(DungeonData, ClearProof)` → `ProofResult { bool Valid; ProofFailure Reason; int Index }`. `DungeonSession.Create`로 재생: `InvalidDungeon`(세션 생성 실패), `MoveBlocked`(`Index`번째 이동이 `Moved`가 아님), `NotCleared`(끝까지 가도 `IsCleared`가 아님), `TrailingMoves`(마지막 이동 전에 이미 `IsCleared`). 성공 조건은 **모든 이동이 `Moved`이고 마지막 이동 직후 처음으로 `IsCleared`**.

### 4.4 Core: 예산과 저장 게이트 (`DungeonBudget`, `DungeonSaver`, `IDungeonStorage`)
**예산** `DungeonBudget.Quote(DungeonData draft, DungeonData savedOrNull)` → `BudgetQuote`:
- `Total` = `DungeonCosts.Calculate(draft).Build`, `Paid` = `savedOrNull`이 있으면 그 `Build`, 없으면 0.
- `Charge` = 자원 종류별 `max(0, Total − Paid)`. **환불 없음**(요소를 줄여도 돌려주지 않는다) [임시]. `UpkeepPerHour`, `IncomePerHour`는 `draft` 기준(표시용).
- `Covers(ILedger)`: `ledger.Balances.Covers(Charge)`.
- 비용은 항상 데이터에서 계산한다(파일 값 불신). 요소 순서에 무관(기존 불변식 6 그대로).

**저장소** `IDungeonStorage`(Core): `Kind`는 `Saved`(클리어 + 지불 완료) 또는 `Draft`(미완성).
- `bool TryWrite(StorageKind kind, string key, string dungeonJson, string proofJson)`(`Draft`는 `proofJson == null`), `bool TryRead(StorageKind, string key, out string dungeonJson, out string proofJson)`, `IReadOnlyList<string> List(StorageKind)`(키 사전순), `bool Delete(StorageKind, string key)`.
- **키 검증 `StorageKey.IsValid(key)`**: `^[A-Za-z0-9_-]{1,64}$`. 구현체는 모든 메서드 첫 줄에서 호출하고 실패하면 `false`(경로 이탈 방어: 던전 `id`는 파일에서 오는 신뢰하지 않는 문자열이다). 키는 던전 `id`.
- `MemoryDungeonStorage`(Core, 테스트와 샌드박스용): 저장 실패 주입 `FailWrites` 플래그.

**저장 게이트** `DungeonSaver.SaveCleared(DungeonData draft, ClearProof proof, ILedger ledger, IDungeonStorage storage, IClock clock)` → `SaveResult { SaveError Error; BudgetQuote Quote; ProofResult Proof; List<ValidationError> ValidationErrors }`. **아래 순서대로 검사하고 첫 실패에서 부수 효과 없이 반환한다.**
1. `StorageKey.IsValid(draft.Id)` 아니면 `InvalidId`.
2. `DungeonValidator.Validate` 오류가 있으면 `InvalidDungeon`.
3. `DungeonSolver.Solve`(기본 옵션) 결과가 `Unsolvable`이면 `NotSolvable`. `Unknown`(상한 초과)은 통과시킨다(유효한 증명이 더 강한 증거).
4. `proof`가 null이거나 `Verify`가 무효면 `NotCleared`(`Proof`에 사유).
5. `storage.TryRead(Saved, id)`로 기존 저장본을 읽어 `DungeonLoader.Load` 성공하면 baseline, **읽기 실패/손상이면 baseline 없음**(전액 청구, 플레이어에게 불리한 쪽)으로 `Quote`. `ledger.TryDebit(Quote.Charge, "dungeon-build:" + id)`가 `false`면 `InsufficientFunds`.
6. `storage.TryWrite(Saved, id, DungeonWriter.Write(draft), proofJson)`. 실패하면 `ledger.Credit(Quote.Charge, "refund-save-failed:" + id)` 후 `StorageFailed`. 성공하면 `Draft` 항목을 최선 노력으로 삭제한다.
- 쓰기 순서(증명 → 던전)는 구현이 정하되 **중간에 끊겨도 거짓 클리어는 생기지 않는다**(상태는 항상 재생으로 판정). 

**초안** `DungeonDrafts.Save(DungeonData, IDungeonStorage)`: 비용 없음, 게이트 없음(키 검증만), `DungeonWriter.Write`. `Load(storage, key)`: `DungeonReader.TryRead`만(Validator 없음) → `DungeonEditor.FromData`. 읽기 실패는 오류 코드로.
**저장된 던전 열기** `DungeonDrafts.OpenSaved(storage, key)`: `DungeonLoader.Load` + 증명을 읽어 `Verify`한 결과(`ProofState`: `Valid/Missing/Invalid`)를 함께 돌려준다. 편집을 시작하면 그 증명은 편집 후 재생으로 다시 판정된다.

### 4.5 Unity (`Assets/Scripts/Unity/Edit/`, asmdef `DBV.Unity`)
Unity 쪽은 규칙을 갖지 않는다. 막히는지, 비용이 얼마인지, 저장이 되는지는 전부 Core가 답한다.
- **`EditorBootstrap`**(MonoBehaviour): `Awake`에서 `DungeonEditor.NewDungeon`(난수는 `SplitMixRandom`, 시드는 시간 기반이 아니라 `UnityClock` 틱에서 만든 값 한 번), 샌드박스 원장(`Ledger`, 시작 Wood 1000, Stone 1000 [임시], `EditorSandbox` 상수), `FileDungeonStorage`, 도구 컨트롤러 생성. `FixedUpdate`/`Update`에서 규칙을 계산하지 않는다. 테스트용 시험 이음매: `IEditorPointer`(가짜 구현으로 클릭 주입), `IDungeonStorage` 주입.
- **`UnityClock : IClock`**(Unity 쪽, 현재 시각 반환). Core에 `DateTime.Now` 금지는 유지된다.
- **`EditGridView`**: 현재 방의 타일과 엔티티를 `ArtManifest` ID로 그린다(편집이 있을 때 `Revision`이 바뀌면 방을 다시 만든다. 방은 최대 16×12). 시작/목표/링크 끝점/커서는 마커. **새 ID**: `marker.link`, `marker.link_oneway`, `marker.cursor`, `marker.pending`. `GameObject.CreatePrimitive`는 `ArtManifest`에서만 호출한다(기존 규칙). 새 ID마다 `ASSET_REQUESTS.md` 항목.
- **포인터 → 칸**: 순수 함수 `EditPointer.ScreenToCell(CameraFrame, roomW, roomH, screenPoint, viewport)` → `CellRef?`(방 밖이면 null). `QuarterViewCamera.Frame`/`CellToWorld`의 역변환(지면 평면과 광선 교차). Input System `Mouse.current`/터치 없이 마우스 우선. 가림이 심한 위쪽 벽 때문에 벽 칸 클릭이 모호해도, 지면(y=0) 칸 기준으로 판정한다.
- **UI(uGUI, 코드로 생성, 씬 YAML 직접 편집 금지)**: 도구 버튼(바닥/벽/구덩이, 엔티티 종류 `EditorPalette.Allowed` 전부, 지우기, 시작, 목표(출구/보스), 링크, 일방 링크, 스위치 대상), 방 이전/다음/추가/삭제, Undo/Redo, 초안 저장/불러오기, 해결 가능성 확인(`Solve`, 결과 문구), **테스트 플레이**, **저장(클리어 후)**, 상태 패널(`Validate` 첫 오류와 개수, `Quote`의 `Charge`/`Total`/잔액, 증명 상태 `없음/유효`, 유지비/수입 표시). 표시 문자열은 값이 바뀔 때만 갱신한다. 한국어 폰트 확보가 안 되면 영문 라벨로 시작한다(한글 폰트는 `ASSET_REQUESTS.md`).
- **테스트 플레이**: `editor.Snapshot()`을 `DungeonWriter.Write`한 문자열을 기존 `PlayBootstrap.Initialize(string json, IPlayerInput input)`에 넘긴다(편집 UI는 숨김). `Validate`가 오류이거나 세션 생성이 실패하면 시작하지 않고 사유를 표시. `Cleared` 도달 시 `ClearProof.FromSession`을 만들어 보관하고 편집 화면으로 돌아온다. 재시작 `R`은 기존 동작이고 `History`가 비워진다. 편집 화면으로 돌아와도 보관한 증명은 **저장 때 재생 검증**이 판단하므로 삭제하지 않는다(상태 패널은 현재 던전에 대해 `Verify`를 다시 돌려 표시).
- **`FileDungeonStorage`**: `Application.persistentDataPath/dungeons/{saved|draft}/{key}.json`(+ `{key}.clear.json`). 키 검증은 Core `StorageKey`. 쓰기는 임시 파일에 쓴 뒤 교체(실패하면 `false`). 읽기 오류는 예외가 아니라 `false`.
- **씬**: 메뉴 `DBV/Create Editor Scene`(`Assets/Editor/EditorSceneMenu.cs`)이 `EditorBootstrap`만 있는 `Assets/Scenes/EditorScene.unity`를 저장한다(사람이 수동 점검 때 한 번 실행). PlayMode 테스트는 이 씬에 의존하지 않고 코드로 오브젝트를 만든다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | 전체 Core 테스트 통과 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 450개 이상(기존 374 + 신규) |
| 2 | 편집 명령 단위 테스트: §4.1 표의 모든 명령에 대해 성공 1개 이상, 거부 사유(`EditError`)마다 1개 이상, 실패 시 상태와 `Revision` 불변, `Undo`/`Redo` | 위와 같음 | 통과 |
| 3 | **편집 불변식 퍼즈**: 고정 LCG로 만든 무작위 명령 10000개(실패 명령 포함)를 적용하는 동안 매 단계 §4.1 불변이 성립하고 `Write → TryRead` 왕복이 `Snapshot`과 같다. 같은 시드는 같은 최종 JSON(결정성) | 위와 같음 | 통과 |
| 4 | 도구 컨트롤러: 도구마다 클릭 결과, 링크/스위치 2단계 클릭, `Cancel`, `Erase`의 세 경우 | 위와 같음 | 통과 |
| 5 | **증명-솔버 일치**: 솔버 샘플 `solvable` 전부와 `first_dungeon`에서 솔버 경로를 `ClearProof`로 만들면 `Verify`가 `Valid`. 경로를 한 칸 바꾸기/중간에서 자르기/뒤에 이동 추가/빈 문자열이면 각각 `MoveBlocked`/`NotCleared`/`TrailingMoves`/거부. `Valid` 증명이 있는 던전은 솔버가 `Unsolvable`을 내지 않는다. 불가능 샘플 전부는 어떤 증명도 `Valid`가 되지 않는다(솔버 경로가 없는 던전에서 무작위 입력열 1000개 시도) | 위와 같음 | 통과 |
| 6 | 증명 JSON: 정상 왕복, §6의 변조/오류 샘플 전부 거부(무예외), 크기 한도 | 위와 같음 | 통과 |
| 7 | `DungeonSession.History`: 막힌 이동은 기록 안 됨, `Restart` 후 비어 있음, `Count == MoveCount`, 기존 세션/모션 테스트 모두 통과 | 위와 같음 | 통과 |
| 8 | 예산: `Quote` 골든(`first_dungeon`의 `Total`은 `DungeonCosts`와 일치), 증가분만 청구, 감소는 환불 없음(`Charge` = 0), 새 던전 전액 | 위와 같음 | 통과 |
| 9 | **저장 게이트와 보존 법칙**: 게이트 순서(6개 오류 각각, 앞선 오류가 우선), 성공/잔액 부족/증명 무효/저장 실패 4경로에서 `Σ Transactions.SignedDelta == Balances − InitialBalances`, 저장 실패 후 잔액이 저장 전과 같음, 부수 효과 없는 실패는 거래 0건 | 위와 같음 | 통과 |
| 10 | 저장소: `StorageKey` 거부 목록(§6), `MemoryDungeonStorage` 왕복, `Draft` 왕복(미완성 스위치 포함), `OpenSaved`의 `ProofState` 3가지 | 위와 같음 | 통과 |
| 11 | Core 순수성(UnityEngine/DateTime/System.Random 없음) | `Get-ChildItem Assets/Scripts/Core -Recurse -Filter *.cs \| Select-String -Pattern '^\s*[^/\s].*(UnityEngine\|DateTime\.(Now\|UtcNow)\|System\.Random)'` | 출력 없음 |
| 12 | Village와 Dungeon 상호 비참조 | `Get-ChildItem Assets/Scripts/Core/Dungeon -Recurse -Filter *.cs \| Select-String -Pattern 'Village'` 와 `Get-ChildItem Assets/Scripts/Core/Village -Recurse -Filter *.cs \| Select-String -Pattern 'Dungeon'` | 둘 다 출력 없음 |
| 13 | Unity 쪽에 규칙/비용/차감이 없다, 프리미티브 생성은 `ArtManifest`에서만 | `Get-ChildItem Assets/Scripts/Unity -Recurse -Filter *.cs \| Select-String -Pattern 'DungeonSolver\|PuzzleModel\|DungeonValidator\|DungeonCosts\|TryDebit\|\.Credit\('` 와 `... \| Where-Object { $_.Path -notlike '*ArtManifest*' } \| Select-String -Pattern 'CreatePrimitive'` (후자는 파일 목록을 먼저 거른 뒤 검색) | 둘 다 출력 없음 |
| 14 | Unity EditMode 통과: `ScreenToCell`(모든 칸 중심을 투영했다가 되돌리면 같은 칸, 방 밖은 null), `ArtManifest` 완전성(새 ID 포함), `FileDungeonStorage` 임시 폴더 왕복과 키 거부, 기존 Core/EditMode 테스트 | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 (10/11/198은 "실행 못 함" 보고) |
| 15 | Unity PlayMode 통과(§6 시나리오 4개) | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0 (10/11/198은 "실행 못 함" 보고). **`total`이 0이 아님을 확인** |
| 16 | 수동 점검표(§6) | 사람이 직접(루프 판정 대상 아님) | 종료 보고에는 "사람 확인 필요"로 적는다 |

## 6. 검증 데이터
- **재사용**: 솔버 샘플 `Assets/Tests/Core/Samples/solver/manifest.json`(`solvable`/`unsolvable`/`unknown`), `Assets/Content/Dungeons/first_dungeon.json`. 새 샘플 파일은 만들지 않는다(증명 변조 샘플은 테스트 안의 문자열).
- **불변식**
  1. 편집 불변(§4.1)과 왕복: 조건 3이 보호.
  2. 증명이 유효하면 솔버는 `Unsolvable`이 아니다. 불가능 샘플은 증명이 없다: 조건 5가 보호.
  3. **보존 법칙**: 저장의 모든 경로에서 잔액 변화 = 거래 합계. 실패 경로는 잔액이 저장 전과 같다: 조건 9가 보호.
  4. 비용은 데이터에서 계산한다(파일/증명에 비용 필드 없음). 환불 없음.
  5. 같은 시드와 명령열이면 같은 던전 JSON(결정성).
  6. 저장소 키는 `^[A-Za-z0-9_-]{1,64}$`만 통과.
- **증명 JSON 오류 샘플**(전부 거부, 무예외): 최상위가 배열/문자열, 빈 문자열, `moves` 없음, `moves`가 숫자/null, `moves`에 `X`/소문자/공백, 빈 `moves`, 20001자, `schemaVersion` 2/문자열/소수, 모르는 필드, 중복 `moves` 키, 후행 쉼표, 주석, 최상위 뒤 추가 텍스트, 64 KB 초과.
- **키 거부 목록**: `""`, `"../x"`, `"a/b"`, `"a\\b"`, `"."`, `".."`, `"a b"`, `"a.json"`, 65자, `"한글"`, `"x\0"`, `null`, `"CON"`은 문자 규칙상 통과하므로 Windows 예약 이름은 Unity 구현에서 파일명에 접두사(`dbv_`)를 붙여 회피한다.
- **PlayMode 굵은 시나리오**(전부 가짜 포인터와 `Tick()` 직접 호출, 실제 키 입력/프레임 대기 없음):
  1. 부트스트랩이 새 던전을 만들고 그리드 오브젝트 수가 타일 수와 엔티티/마커 수에 맞다.
  2. 가짜 클릭으로 문+열쇠를 놓고 시작→목표를 이어도 저장은 `NotCleared`로 거부되고 원장 거래 0건, 저장소 비어 있음.
  3. 테스트 플레이에서 솔버 경로를 "계속 누름"으로 재생하면 증명이 만들어지고, 저장 성공: 원장이 `Charge`만큼 줄고 저장소에 `Saved`가 있고 `Draft`는 사라진다.
  4. 저장된 던전을 열어 엔티티를 하나 막히게 놓으면(길 차단) 증명 상태가 무효가 되고 저장이 거부되며, `Undo` 후 다시 유효해져 저장 시 `Charge`는 0이다(증가분 없음).
- **수동 점검표**(사람, 10분): (1) 메뉴 `DBV/Create Editor Scene` 실행 후 씬 재생, (2) 벽/바닥/구덩이 칠하기와 마우스 칸 정확도(쿼터뷰에서 클릭한 칸이 맞는지), (3) 엔티티 배치/지우기, (4) 링크 만들기(두 번 클릭)와 일방 링크, (5) 스위치 대상 지정, (6) 방 추가/삭제/전환, (7) Undo/Redo, (8) 해결 가능성 확인 문구, (9) 테스트 플레이 → 클리어 → 편집으로 복귀, (10) 클리어 전 저장 거부 문구, 클리어 후 저장하고 비용이 차감됨, (11) 종료 후 다시 실행해 저장본 열기, (12) UI 가독성과 조작 순서(어색한 곳 메모).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 새 던전 템플릿(방 크기, 시작, 목표) | 11×8, (1,1), (9,6) | `DungeonEditor` 상수 |
| 방 추가 크기 범위 | 3~16 × 3~12 (`DungeonLimits`) | `DungeonLimits` |
| undo 단계 수 | 100 | `DungeonEditor` 상수 |
| 증명 이동 수 상한 / 파일 크기 상한 | 20000 / 64 KB | `ClearProof` 상수 |
| 환불 | 없음 | `DungeonBudget` |
| 칸당 엔티티 수, 예약 칸(시작/목표/링크 끝점) 엔티티 금지 | 1, 금지 | `DungeonEditor` 규칙 |
| 솔버 `Unknown`은 증명이 있으면 통과 | 통과 | `DungeonSaver` |
| 샌드박스 원장 시작 자원(마을 연결 전까지 디버그용, UI에 "SANDBOX"로 표시) | Wood 1000, Stone 1000 | `EditorSandbox` |
| UI 라벨 언어(한글 폰트 확보 후 UI 정리 때 함께 정한다) | 영문 | 라벨 상수 한 곳 |
| 던전 이름(이름 입력 UI는 UI 정리 때 함께 정한다) | "새 던전" 고정 | `DungeonEditor` 상수 |
| 저장 경로 | `persistentDataPath/dungeons/{saved,draft}` | `FileDungeonStorage` |
| 손상된 기존 저장본이면 전액 청구 | 전액 | `DungeonSaver` |

## 8. Open Questions
Open Questions: (없음)

2026-11-21 결정: Q1 `Unknown` 저장 허용(유효한 증명이 있을 때), Q2 환불 없음 + 증가분만 청구 유지, Q3 시작/목표/링크 끝점 칸 엔티티 금지 유지, Q4 샌드박스 원장(마을 저장과 마을 화면이 생길 때 `ILedger`만 교체), Q5 영문 라벨, Q6 이름 입력 UI 없음. Q5/Q6은 이후 UI 전반을 다룰 때 함께 다시 정한다.

## 9. 제약
- Core는 UnityEngine 참조 금지, 새 패키지 금지, 결정성(`IClock`/`IRandom`), 예외 대신 오류 코드. `Packages/manifest.json`/`ProjectSettings`/`*.asmdef`/`scripts/`/`*.csproj` 수정 금지, 씬/프리팹 YAML 직접 편집 금지, `.meta`는 Unity가 만든 것을 에셋과 함께 커밋.
- 편집/예산/증명 규칙을 Unity 쪽에 복제하지 않는다. Core 호출만(조건 13).
- 던전 JSON과 증명 JSON은 신뢰하지 않는 입력이다(M6에서 외부 파일이 들어온다). 저장소 키는 항상 검증한다.
- 아트는 플레이스홀더만(ID는 `ArtManifest`). 이미지/모델/오디오/폰트를 받지 않는다. 폰트는 `ASSET_REQUESTS.md`.
- 기대값을 구현에 맞춰 바꾸지 않는다. 명세가 틀렸다고 판단되면 `docs/PROPOSALS.md`에 쓰고 멈춘다.
- 반복 순서 권장: `History` → 편집기 + 퍼즈 → 도구 컨트롤러 → 증명 → 예산 → 저장 게이트/저장소 → Unity(포인터 변환, 뷰, UI, 저장소, 부트스트랩) → Unity 테스트. `test-unity.ps1`은 Unity 코드를 건드린 반복에서만 돌리고 마지막 반복에서 EditMode와 PlayMode 둘 다 돌린다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `e3c4ef1`(Core), `66666ea`(Unity), `f0d76e0`(docs). 조건 1~15 충족(`test-core` 570, EditMode 609, PlayMode 13), 조건 16(수동 점검)은 사람 확인 대기. 구현 선택 8건은 `decisions.md` 2026-11-21 항목에서 승인.
- `/goal` 프롬프트: `docs/LOOPS.md`의 "M5 에디터"(승인 후 추가). 상한(반복 20회)과 마감은 `LOOPS.md` 형식을 따른다. 종료 시 `end-of-day`를 루프 모드로 실행한다.
