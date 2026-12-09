# 엔티티 방향(facing) — 구현 명세

> 상태: 구현됨(①~③ 완료, 사람 점검 완료) · 마지막 업데이트: 2026-12-02
> 대화 모드 작업이었다. 순서: Core(필드, 검증, 편집 명령, 선택 상태, 시험) → Unity(화면, 선택 표시, 회전 버튼/키). 사람 점검 뒤 나온 후속 요청(놓기 방식, 미리보기)은 `docs/specs/_archive/entity-placement.md`에서 다룬다.
> 2026-12-02 사용자 결정: (1) 회전은 **엔티티 선택 + `R`/버튼**(현재 에디터는 임시이고 유저에게 익숙한 방식으로 간다), (2) **놓을 때 자동 규칙의 값을 저장**한다.

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없고 [임시] 값은 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터가 정의돼 있다 (§6)

## 1. 목적
판 모양 모델(문, 폭탄 벽)을 제작자가 90도 단위로 돌릴 수 있게 한다. 조작은 일반 게임 편집기처럼 "엔티티를 눌러 선택하고 `R` 또는 버튼으로 돌린다"이다. 지금은 `RoomLayout.PanelYaw`가 이웃 벽을 보고 자동으로 정해서, 방 한가운데 놓인 문처럼 이웃 규칙으로 방향을 알 수 없는 경우를 고를 수 없다(`decisions.md` 2026-12-01). 방향은 **화면 전용**이며 플레이, 솔버, 비용, 증명에 영향을 주지 않는다.

## 2. 범위
- **포함**: 스키마 선택 필드 `facing`, 읽기/검증/쓰기, 편집 명령 `RotateEntity`, **엔티티 선택 상태와 선택 표시**, `R`/버튼 회전, 방 프리셋/복사에서 값 보존, 자동 규칙을 Core로 이동(놓을 때 초기값 계산용), 에디터와 플레이 화면이 `facing`을 따르기.
- **범위 밖**: 판 모양이 아닌 엔티티(열쇠, 스위치, 기둥, 적 등)의 방향, 플레이어/적의 바라보는 방향(`PlayerMotion.Facing`은 별개), 선택한 엔티티의 다른 속성 편집(열쇠 종류 등, 선택 상태는 이를 위한 기반만 둔다), 여러 개 선택, 드래그 이동, 15도 단위 같은 자유 회전, 새 모델 연결.

## 3. 기준 문서
- `docs/specs/DUNGEON_SCHEMA.md` §1, §2.1~2.3 (필드 추가, 읽기/검증 규칙)
- `docs/decisions.md` 2026-12-01 "모델 연결표는 코드 표로, 판 모양 방향은 이웃 벽 규칙으로"
- `docs/specs/_archive/m6-3-art-mapping.md` §8 (판 모양 회전 규칙)
- `docs/specs/_archive/m5-editor.md` §4.2 (도구와 편집 명령 구조)

## 4. 규칙과 모델

### 4.1 스키마 (`DUNGEON_SCHEMA.md` 변경안)
엔티티 객체에 선택 필드를 더한다.
```json
{ "id": "e2", "type": "door_locked", "pos": [5, 4], "facing": 90, "params": { "lock": "key_small" } }
```
- `facing`: 정수 `0`, `90`, `180`, `270` 중 하나. 단위는 도이고 **`ArtManifest.AddYaw`에 넘기는 값과 같다**(0 = 판이 x축으로 넓음, 위에서 볼 때 같은 회전 방향으로 90씩).
- **생략하면 "자동"**이다(현재 `PanelYaw` 규칙으로 그린다). 이는 **이전에 만든 파일을 위한 호환 규칙**이고, 에디터는 새로 놓는 판 모양 엔티티에 항상 값을 저장한다(§4.4). 기존 파일은 모두 그대로 유효하다.
- 허용 type은 닫힌 목록이다: `door_locked`, `door_switch`, `bomb_wall` **[임시]**(판 모양 모델). 그 밖의 type에 `facing`이 있으면 거부한다. 목록은 `EntityFacing.IsAllowed(type)` 한 곳에 둔다.
- `schemaVersion`은 1 유지 **[임시]**. 대가: `facing`이 든 파일은 이 필드를 모르는 이전 빌드에서 `UnknownField`로 거부된다(읽기 단계는 모르는 필드를 조용히 무시하지 않는 규칙). 1인 개발이고 같은 빌드끼리만 공유한다고 보고 받아들인다.
- Writer는 `facing`이 있을 때만 쓴다(`pos` 다음, `params` 앞). 없으면 출력이 지금과 바이트 단위로 같다 → **기존 던전의 `ShareEnvelope.ContentHash`가 바뀌지 않는다**(M7 식별자 보호). `facing`이 있으면 해시에 포함된다(정규화 JSON의 일부). 새로 만든 던전은 판 모양마다 `facing`이 있으므로 같은 모양이어도 이전 빌드로 만든 던전과 해시가 다르다(의도된 것).

### 4.2 오류 코드
| 단계 | 코드 | 조건 |
|---|---|---|
| 읽기 | `WrongFieldType` | `facing`이 정수가 아님(소수, 문자열, null, 불리언) |
| 검증 | `InvalidFacing` (신규) | 값이 0/90/180/270이 아님(음수, 45, 360 등). 경로 `...entities[i].facing` |
| 검증 | `FacingNotAllowed` (신규) | 허용 목록 밖의 type에 `facing`이 있음 |

### 4.3 Core 모델
- `EntityData.Facing`: `int?`(null = 자동). C# 9 호환.
- `EntityFacing`(신규, `Core/Dungeon`, 순수 정적):
  - `IsAllowed(EntityType)`, `IsValid(int)`.
  - `Auto(RoomData room, int x, int y)`: 지금 `RoomLayout.PanelYaw`의 규칙을 **그대로 옮긴다**(좌우가 모두 벽/방 밖이면 0, 위아래가 모두 벽/방 밖이면 90, 그 밖에는 0). 방 밖은 벽으로 본다.
  - `Resolve(RoomData room, EntityData e)`: `e.Facing ?? Auto(room, e.Pos.X, e.Pos.Y)`.
  - `Period(EntityType)`: 모델이 몇 도마다 같아 보이는가. 판 모양은 180 **[임시]**. 회전 명령이 쓴다.
- `Auto`는 이제 두 곳에서만 쓰인다: (1) 놓을 때의 초기값, (2) `facing`이 없는 옛 파일을 그릴 때(`Resolve`).
  - `RoomLayout.PanelYaw`는 `EntityFacing.Auto`를 부르는 얇은 래퍼로 남긴다(기존 시험 유지, 값 동일).
- 복제/프리셋: `DungeonClone.CopyRoom`과 `DungeonEditor.BuildPresetEntities`(현재 `new EntityData { Id, Type, Pos, Params }`로 새로 만들어 `Facing`을 떨어뜨림)가 `Facing`을 복사한다. 사용자 프리셋 파일은 방 JSON이므로 Writer/Reader를 따른다.

### 4.4 편집 명령 `DungeonEditor.RotateEntity(string id)`
- 현재 방향 = `EntityFacing.Resolve`. 새 방향 = `(현재 + 90) % Period(type)`. 판 모양(Period 180)은 `0 → 90 → 0 …`이다(180/270은 만들지 않는다). 스키마는 4값을 받지만 지금 모델에서는 눈에 보이는 차이가 없는 값으로 도는 일을 피한다 **[임시]**.
- 결과는 항상 **명시 값**(`Facing` = 0 또는 90)으로 저장한다. 자동 상태로 되돌리는 명령은 없다. `facing`이 없는 옛 엔티티를 돌리면 `Resolve` 값에서 출발해 명시 값이 된다.
- 실패: 없는 id → `UnknownEntity`, 허용 목록 밖 type → `UnsupportedType`(기존 `EditError` 재사용, 신규 코드 없음).
- `Commit()`으로 undo 한 단계. 예산/증명 게이트는 기존처럼 저장 때 판정한다(방향은 비용과 증명에 영향 없음).
- **놓을 때**: `PlaceEntity`는 허용 type이면 `Facing = EntityFacing.Auto(room, x, y)`를 저장한다(결정 2). 이후 이웃 벽을 고쳐도 방향은 변하지 않는다.
- **옮길 때**: `MoveEntity`는 `Facing`을 그대로 둔다(일반 편집기처럼 방향 유지, 자동 재계산 없음). 다른 통로로 옮기면 사용자가 다시 돌린다. 이것이 결정 2의 알려진 대가다.
- 방 프리셋 적용/덮어쓰기는 프리셋에 든 `Facing`을 그대로 복사한다(`facing`이 없는 옛 프리셋은 없는 채로, 자동으로 그려진다).

### 4.5 엔티티 선택과 회전 조작
**선택 상태(Core, 순수)**: `EditorToolController`에 `SelectedEntityId`를 둔다.
- 새 도구 `ToolKind.Select`(포인터 도구, 에디터 도구 줄 맨 앞 버튼 `Select`/`선택`)를 추가한다. 이 도구로 엔티티가 있는 칸을 누르면 그 엔티티가 선택되고, 빈 칸(또는 엔티티 없는 칸)을 누르면 선택이 풀린다. 이 도구는 칸을 바꾸지 않으므로 `EditResult`는 항상 성공이다.
- **엔티티를 놓으면 방금 놓은 엔티티가 자동으로 선택된다**(바로 `R`로 돌릴 수 있게). 다른 도구로 바꾸면 선택은 유지되고, 도구가 `Select`일 때만 눌러서 바꿀 수 있다. 선택된 엔티티가 지워지거나(Erase, undo, 방 삭제, 편집기 교체) 존재하지 않게 되면 `SelectedEntityId`는 null이다(읽을 때 존재를 확인한다. 저장해 둔 id가 낡아도 안전).
- 활성 방을 바꿔도 다른 방의 엔티티 선택은 유지하지 않는다: 선택은 현재 활성 방의 엔티티일 때만 유효하다 → 읽을 때 방도 확인한다.
- 선택의 쓰임: 지금은 회전뿐이다. 선택 상태 자체는 이후 속성 편집(열쇠 종류 등)이 쓸 수 있도록 일반적으로 둔다(범위 밖: 그 기능).

**회전 조작(Unity)**:
- `R` 키: 편집 모드(`EditorMode.Edit`)에서만, 선택된 엔티티가 있고 허용 type이면 `RotateEntity`. 확인창이 열려 있거나 프리셋 팝업이 열려 있으면 무시한다. 테스트 플레이 모드의 `R`(재시작)은 별개 모드라 겹치지 않는다(에디터 모드는 `EditorMode`로 분리돼 있음).
- 화면 버튼: 선택된 엔티티가 회전 가능할 때만 보이는 `Rotate`/`회전` 버튼(키 `editor.btn.rotate`). 같은 `RotateEntity`를 부른다(터치/마우스 사용자용). `EditorUi.AddAction` 규칙, 오브젝트 이름은 영문.
- 선택 표시: 선택된 엔티티 칸에 눈에 띄는 표식(`ArtManifest` ID `marker.selection`, 임시 모양 = 커서보다 조금 큰 노란 원판 플레이스홀더. 기존 `marker.*` 관례대로 `ASSET_REQUESTS.md`에 P3로 올렸다). 표식은 에디터 뷰에만 있고 플레이/탐험에는 나오지 않는다.
- 상태 줄: 선택된 엔티티가 있으면 `선택: 잠긴 문 (e2) · 방향 90°`처럼 종류와 방향을 보여 준다(`editor.status.selected`).

### 4.6 Unity 화면
- `RoomView`(플레이)와 `EditGridView`(에디터)는 `PanelYaw(room, x, y)` 대신 `EntityFacing.Resolve(room, e)`를 `AddYaw`에 넘긴다. 다른 로직은 그대로.
- 회전하면 그 방의 뷰가 다시 만들어져(방 키 변경) 즉시 반영된다. 별도 애니메이션 없음. 선택 표식은 뷰를 다시 만들어도 같은 엔티티에 유지된다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 전체 통과, 기존 기대값 변경 없음 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 757 + 신규 시험 수(§6) |
| 2 | Unity EditMode/PlayMode 전체 통과, 기존 기대값 변경 없음 | `powershell -File scripts/test-unity.ps1` (에디터 닫힌 상태) | 종료 코드 0, 실패 0 |
| 3 | 기존 샘플 던전의 `ContentHash`가 변하지 않는다 | 골든 해시 시험(§6)을 `test-core.ps1`이 포함 | 통과 |
| 4 | Core에 `UnityEngine`/`DateTime.Now`/`System.Random` 없음 | `docs/LOOPS.md` 순수성 점검 패턴 | 일치 0건 |
| 5 | 사람 점검: 에디터에서 문을 놓으면 자동 선택되고, `R`과 `회전` 버튼이 둘 다 문 모델을 돌리며, 이웃 벽을 고쳐도 방향이 그대로이고, 저장 후 다시 열거나 탐험에서 같은 방향이다. 선택 도구로 다른 엔티티/빈 칸을 누르면 선택이 바뀌거나 풀린다 | 수동(Unity Editor) | 확인 |

## 6. 검증 데이터
Core(NUnit, 순수):
1. 읽기: `facing` 0/90/180/270 정상, 생략 정상, `90.0`/`"90"`/`null`/`true` → `WrongFieldType`.
2. 검증: `45`, `-90`, `360` → `InvalidFacing`. 허용 밖 type(`key_small`, `switch`, `push_block` …)의 `facing` → `FacingNotAllowed`. 판 모양 3종은 통과.
3. Writer: `Facing == null`이면 출력에 `facing` 문자열이 없다. 있으면 `pos` 다음에 쓴다. 왕복(읽기→쓰기→읽기)에서 보존.
4. 골든 해시: 기존 `Assets/Tests/Core/Samples/dungeon/valid/*`의 `ContentHash`가 변경 전 값과 같다(변경 전 값을 시험에 고정). `facing`이 든 던전은 없는 던전과 해시가 다르다.
5. `EntityFacing.Auto`: 기존 `PanelYaw_FollowsTheWallsAroundTheCell` 시험의 4가지 경우와 같은 값. 방 가장자리(방 밖은 벽).
6. `PlaceEntity`: 허용 type은 `Facing`이 `Auto` 값으로 저장되고(좌우 벽 → 0, 위아래 벽 → 90, 한가운데 → 0), 허용 밖 type은 `null`. 놓은 뒤 이웃 벽을 바꿔도 `Facing`이 변하지 않는다.
7. `RotateEntity`: 0 → 90 → 0, 같은 명령 반복이 결정적, `facing`이 없는 옛 엔티티는 `Resolve` 값에서 출발해 명시 값이 됨, undo 한 번에 이전 값으로 원복, 없는 id → `UnknownEntity`, 허용 밖 type → `UnsupportedType`, `MoveEntity` 뒤에도 `Facing` 유지.
8. 복제/프리셋: `CopyRoom`, 프리셋 만들기/적용(`BuildPresetEntities`), 사용자 프리셋 저장/불러오기에서 `Facing` 보존(없는 값은 없는 채로).
9. 불변식: 같은 던전에 `facing`을 붙이거나 바꿔도 `DungeonSolver` 결과(상태, 경로), `DungeonCosts`, `ClearProof` 재생 결과가 같다.
10. 선택(`EditorToolController`): `Select` 도구로 엔티티 칸 → 선택, 빈 칸 → 해제; 엔티티를 놓으면 자동 선택; 선택된 엔티티를 Erase/undo/방 삭제하면 `SelectedEntityId`가 null; 활성 방이 바뀌면 null; `Select` 도구는 데이터를 바꾸지 않고(undo 스택 불변) 항상 성공; 도구를 바꿔도 선택 유지.

Unity:
- EditMode: `EntityFacing.Resolve`의 명시 값이 `AddYaw` 회전에 반영(`ArtCatalogTests`와 같은 방식), 문구 키 집합·`{n}` 일치 시험이 새 키(`editor.btn.select`, `editor.btn.rotate`, `editor.status.selected`)를 포함.
- PlayMode: 문을 놓으면 선택 표식이 생기고, 회전 버튼 훅과 `R` 입력(가짜 키보드)이 둘 다 뷰의 문 방향을 바꾼다. 확인창/프리셋 팝업이 열린 동안 `R`은 무시된다. 선택 해제 시 표식과 회전 버튼이 사라진다(`InvokeSlotButton` 같은 기존 훅 또는 가짜 포인터 사용).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 허용 type 목록 | `door_locked`, `door_switch`, `bomb_wall` | `EntityFacing.IsAllowed` |
| 회전 주기(판 모양) | 180도(0↔90만 돈다) | `EntityFacing.Period` |
| `schemaVersion` | 1 유지 | `DUNGEON_SCHEMA.md` |

## 8. Open Questions
비어 있음. 결정된 것(2026-12-02): 회전은 엔티티 선택 + `R`/버튼, 놓을 때 자동 규칙의 값을 저장, 옮길 때 방향 유지, 자동으로 되돌리는 명령 없음.
- 구현 중 정할 작은 것(막히면 사용자에게 묻는다): 선택 표식의 모양(임시 플레이스홀더), `Select` 도구 버튼의 위치.

## 9. 제약
- Core는 `UnityEngine` 참조 금지, 새 패키지 금지, 결정성 유지. 시험은 순수 NUnit(`Has.None.EqualTo` 규칙 포함).
- `Packages/manifest.json`, `*.asmdef`, `ProjectSettings/*.asset` 수정 없음(필요해지면 먼저 묻는다).
- 새 에디터 문구는 `UiTextEnEditor`/`UiTextKoEditor`에 같이 추가한다. 새 Unity 코드에 `DungeonSolver|PuzzleModel|DungeonValidator|DungeonCosts|TryDebit|.Credit(` 문자열을 주석에도 쓰지 않는다.
- 엔티티 방향은 솔버 상태, 비용, 증명 형식을 바꾸지 않는다. 바꿔야 한다면 그 변경은 이 명세를 벗어난 것이므로 멈추고 묻는다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `0ba92c2`(docs), `5e65fe2`(feat: 엔티티 방향과 선택/회전 편집)
- 검증(2026-12-02): `test-core.ps1` 820/820, EditMode 1000/1000, PlayMode 103/103(`-Platform PlayMode`로 따로 실행). 사람 점검: 에디터에서 확인함(놓기 방식과 미리보기 후속 요청 있음).
- 대화 모드 작업이라 `/goal`은 쓰지 않는다. GO 후 단계: ① Core 데이터(필드, 읽기/검증/쓰기, `EntityFacing`, 복제/프리셋, 시험) → 사용자 확인 → ② Core 편집(`PlaceEntity` 초기값, `RotateEntity`, 선택 상태와 `Select` 도구, 시험) → 사용자 확인 → ③ Unity(화면 연결, 선택 표식, `R`/회전 버튼, `Select` 버튼, 문구, 시험).
