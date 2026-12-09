# 엔티티 놓기 방식과 커서 미리보기 — 구현 명세

> 상태: 구현됨(①②단계 완료, 사람 점검 완료) · 마지막 업데이트: 2026-12-02
> 대화 모드 작업이다. 사용자가 이 문서를 읽고 §8을 정한 뒤 GO를 줘야 코드를 시작한다. 순서: ① Core(놓기 방식, 취소 규칙, 놓을 방향, `PlaceEntity` 방향 인자) → ② Unity(연속 버튼, Ctrl, Esc, 미리보기). 단계마다 사용자 확인.
> 출처: `docs/specs/_archive/entity-facing.md` 사람 점검(2026-12-02)에서 나온 요청 두 가지. (1) 문을 놓은 뒤 다른 곳을 누르면 계속 문이 놓여서 불편하다. (2) 선택한 물건이 커서에 붙어 보이면 좋겠다(엔드필드, 드래곤 빌리지 3처럼). **반투명은 이번에 하지 않는다**(후속 작업).

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나 [임시] 값 하나로 격리돼 있다 (§8 결정 완료)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터가 정의돼 있다 (§6)

## 1. 목적
엔티티를 놓는 조작을 일반 게임 편집기에 가깝게 만든다. 기본은 "한 번 놓으면 끝"이고(놓은 것이 바로 선택되어 `R`로 돌릴 수 있다), 연속으로 놓으려면 명시적으로 켠다. 놓기 전에는 커서 칸에 놓일 모습이 미리 보이고, 놓기 전에 `R`로 방향을 정할 수 있다.

## 2. 범위
- **포함**: 엔티티 도구의 1회 놓기와 `연속` 모드(버튼, Ctrl), Esc/우클릭 복귀 규칙, 놓을 방향 상태와 `R`, `PlaceEntity`의 방향 인자, 놓을 수 있는지 검사하는 함수, 커서 칸 미리보기(불투명), 한/영 문구, 상태 줄 표시.
- **범위 밖**: **반투명 미리보기**(후속. 지금 재질은 투명을 지원하지 않아 셰이더 수정이나 틴트 대체를 따로 검토한다), 터치 환경의 미리보기(터치에는 호버가 없다), 엔티티 이외 도구(바닥, 벽, 구덩이, 시작, 목표, 링크, 스위치 대상, 지우개)의 놓기 방식 변경, 드래그로 이동, 여러 개 선택.

## 3. 기준 문서
- `docs/specs/_archive/entity-facing.md` §4.4~4.6 (놓을 때 방향 저장, 선택 상태, `R`/회전 버튼)
- `docs/specs/_archive/m5-editor.md` §4.2 (도구와 취소 구조), `docs/specs/_archive/m5-1-editor-ux.md` (포인터 입력, 클릭은 뗄 때 확정)
- `docs/decisions.md` 2026-12-02 "엔티티 방향 `facing`은 화면 전용 선택 필드이고 놓을 때 값을 저장한다"

## 4. 규칙과 모델

### 4.1 한 번 놓기 (Core, `EditorToolController`)
- `Entity` 도구로 엔티티를 **놓는 데 성공하면 도구가 `Select`로 돌아가고**, 방금 놓은 엔티티가 선택된 채로 남는다(지금도 자동 선택된다).
- 놓기가 **실패하면 도구는 그대로**다(다른 칸을 눌러 다시 시도할 수 있다).
- 이 규칙은 `Entity` 도구에만 적용한다. 바닥/벽/구덩이 칠하기는 지금처럼 연속이고, 시작/목표/링크/스위치 대상/지우개도 그대로다(§8-2).
- **연속 모드**: `EditorToolController.RepeatPlacement`(bool, 기본 `false`). 켜져 있으면 놓은 뒤에도 `Entity` 도구가 유지된다(지금과 같은 동작). 도구를 바꾸거나 에디터를 바꿔도 켜짐 여부는 유지된다(사용자가 끌 때까지).
- **Ctrl+클릭**: `Click(roomId, x, y, bool keepTool)`. `keepTool`이 참이면 이번 한 번은 연속 모드가 꺼져 있어도 놓은 뒤 도구가 유지된다(Unity에서는 Ctrl을 누르는 순간 연속 모드도 토글되므로 §4.6 참고). 기존 `Click(roomId, x, y)`는 `keepTool = false`로 이를 부른다.

### 4.2 취소 (Core)
Esc/우클릭이 지금 부르는 `Cancel()`은 대기 중인 링크/스위치 선택만 지운다. 새 메서드 `CancelOrDeselect()`를 둔다(Unity의 취소 입력이 부른다):
1. 대기 중인 링크/스위치 선택이 있으면 그것만 취소한다(지금과 같음).
2. 아니면 `Entity` 도구가 선택돼 있으면 `Select` 도구로 돌아가고 놓을 방향(§4.4)을 비운다. 엔티티 선택은 유지한다.
3. 아니면 `Select` 도구에서 엔티티가 선택돼 있으면 선택을 푼다.
4. 그 밖에는 아무 일도 하지 않는다(다른 도구는 Esc로 바뀌지 않는다).
- 한 번의 입력은 위 중 **하나만** 한다(문을 놓는 도중 Esc 한 번으로 도구 복귀와 선택 해제가 같이 일어나지 않는다).
- 확인창, 프리셋 팝업, 방 추가/이동 모드가 열려 있을 때의 취소는 지금처럼 그 쪽이 먼저 처리한다(`UpdateEditor`의 기존 순서 유지).

### 4.3 놓을 방향 (Core)
- `EditorToolController.PlacementFacing`: `int?`. `null`이면 "칸의 자동 규칙"(`EntityFacing.Auto`)을 쓴다. `Entity` 도구와 엔티티 종류를 바꾸면 `null`로 돌아간다(다른 물건에 이전 방향이 따라가지 않는다). 연속 모드에서 같은 도구로 계속 놓는 동안에는 유지된다(방향을 한 번 정하면 여러 개를 같은 방향으로 놓을 수 있다).
- `PlacementFacingAt(roomId, x, y)`: 지금 이 칸에 놓으면 저장될 방향(`PlacementFacing ?? Auto(그 칸)`). 방향을 가질 수 없는 type이거나 도구가 `Entity`가 아니면 `null`. 미리보기가 그리는 값과 실제로 저장되는 값이 같다는 보장이다.
- `RotatePlacement(roomId, x, y)`: `PlacementFacingAt`의 값에 90을 더하고 `EntityFacing.Period`로 접어(0↔90) `PlacementFacing`에 저장한다. 방향을 가질 수 없으면 `InvalidParam`.
- `Click`의 `Entity` 경로는 `PlaceEntity(roomId, type, x, y, PlacementFacing)`을 부른다.

### 4.4 `PlaceEntity`의 방향 인자와 놓을 수 있는지 검사 (Core, `DungeonEditor`)
- `PlaceEntity(roomId, type, x, y, int? facing)` 오버로드. `null`이면 지금처럼 자동 규칙 값을 저장한다. 값이 있으면 허용 type이고 `EntityFacing.IsValid`여야 한다(아니면 `UnsupportedType` / `InvalidParam`). 기존 4인자 `PlaceEntity`는 `facing = null`을 부른다(호출부 호환).
- `CheckPlaceEntity(roomId, type, x, y)`: `PlaceEntity`가 놓기 전에 하는 모든 검사(방, 허용 type, 칸 점유/바닥/예약, 리셋 기둥 인접, 방당 엔티티 수와 리셋 기둥 한도)를 상태 변경 없이 돌려 `EditError`(`None`이면 놓을 수 있음)를 준다. `PlaceEntity`는 이 함수를 써서 검사 규칙이 한 곳에만 있게 한다(복제 금지).

### 4.5 `R` 키와 회전 버튼의 대상 (Unity)
- `Entity` 도구가 선택돼 있고 그 엔티티가 방향을 가질 수 있으면 `R`/회전 버튼은 **놓을 방향**(§4.3)을 돌린다(커서가 가리키는 칸 기준, 커서가 어느 칸도 가리키지 않으면 아무 일도 하지 않는다. 터치는 마지막으로 가리킨 칸이 없으면 자동 규칙 기준으로 시작한다 [임시]).
- 그렇지 않으면 지금처럼 **선택된 엔티티**를 돌린다(`entity-facing.md` §4.5).
- 회전 버튼은 (a) 회전할 수 있는 엔티티가 선택돼 있거나 (b) `Entity` 도구가 방향을 가질 수 있는 type일 때 보인다.

### 4.6 연속 놓기 입력 (Unity)
- **`연속` 토글 버튼**: 도구 패널(`Select` 버튼 아래)에 둔다. 켜지면 `UiTheme.ButtonActive` 색으로 눌린 상태를 보여 준다. 키 `editor.btn.repeat`(영문 `Repeat`, 한글 `연속`). 터치에서도 쓸 수 있다.
- **Ctrl**: `IEditorPointer.RepeatHeld`(Ctrl 왼쪽/오른쪽 중 하나가 눌려 있음). **Ctrl을 누를 때마다 연속 모드가 토글된다**(연속 버튼과 같다, 사람 점검 2026-12-02에서 '누르는 동안만'에서 바꿈. 누르고 있는 동안 다시 토글되지 않는다). 클릭 때는 추가로 `Tools.Click(..., keepTool: Pointer.RepeatHeld)`를 넘긴다. 클릭은 뗄 때 확정된다(`m5-1-editor-ux.md`)는 규칙 그대로이고, 판정은 확정되는 프레임의 Ctrl 상태다.
- **Esc/우클릭**: `UpdateEditor`의 취소 처리의 마지막 `else`가 `Tools.Cancel()` 대신 `Tools.CancelOrDeselect()`를 부른다. 뷰를 새로 그린다(선택 표식, 미리보기, 회전 버튼, 상태 줄).

### 4.7 커서 미리보기 (Unity, 불투명)
- 대상: `Entity` 도구가 선택돼 있고, PC 마우스가 칸을 가리키고 있을 때(`TryPick` 성공, UI 위가 아님, 카메라 제스처 중이 아님, `Pan` 도구가 아님).
- 그리는 것: 가리키는 칸에 그 type의 `ArtManifest` 오브젝트를 **그대로**(불투명) 그린다. 방향은 `PlacementFacingAt`의 값이다(판 모양은 `AddYaw`). 바닥의 흰 커서 원판은 그대로 아래에 보인다.
- 놓을 수 없는 칸(`CheckPlaceEntity != None`)에서는 미리보기에 **빨간 틴트**를 입힌다(결정 2026-12-02). 불투명 모델의 색만 바꾸는 방식이고 투명 처리가 아니다. 틴트 적용 방법(재질 `_BaseColor` 등)은 구현 때 `ArtManifest`/모델 연결표 구조를 보고 정하며, 기존 재질 에셋은 수정하지 않고 인스턴스 속성(`MaterialPropertyBlock`)으로만 바꾼다. 놓을 수 있는 칸에서는 틴트를 지운다.
- 미리보기는 `EditGridView`의 오버레이 아래에 두고(`ObjectCount`와 방 뷰 키에 영향 없음), 가리키는 칸이나 type, 방향이 바뀔 때만 오브젝트를 새로 만들고 그렇지 않으면 위치만 옮긴다(프레임마다 만들지 않는다). `Entity` 도구가 아니면 없앤다.
- 반투명이 아니라서 놓인 것과 구별하기 어렵다는 점은 알려진 한계이고, 반투명 작업에서 해결한다(후속).

### 4.8 문구와 상태 줄
- 새 문구: `editor.btn.repeat`(`Repeat`/`연속`). 상태 줄의 도구 칸에 놓을 때의 방향과 연속 여부를 덧붙인다: `editor.status.placing_facing`(`  Facing {0}°`/`  방향 {0}°`, 사용자가 방향을 정했을 때만)과 `editor.status.repeat`(`  (repeat)`/`  (연속)`, 연속 모드일 때). 방향이 없는 type은 방향 부분을 생략한다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 전체 통과(연속 놓기를 가정한 기존 시험의 고침 포함) | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 820 + 신규 시험 수 |
| 2 | Unity EditMode 전체 통과 | `powershell -File scripts/test-unity.ps1` | 종료 코드 0, 실패 0 |
| 3 | Unity PlayMode 전체 통과(**`-Platform PlayMode`로 따로 실행**, 결과 파일 수정 시각 확인) | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0, 실패 0 |
| 4 | Core에 `UnityEngine`/`DateTime.Now`/`System.Random` 없음 | `docs/LOOPS.md` 순수성 점검 패턴 | 일치 0건 |
| 5 | 사람 점검(에디터): (a) 문을 놓으면 도구가 `선택`으로 돌아가고 다른 곳을 눌러도 문이 더 놓이지 않는다 (b) `연속` 버튼을 켜거나 Ctrl+클릭하면 계속 놓인다 (c) Esc/우클릭이 놓기 도구에서 `선택`으로 돌아가고 한 번 더 누르면 선택이 풀린다 (d) 커서 칸에 놓일 모습이 보이고 `R`로 놓기 전에 방향이 바뀌며 실제로 그 방향으로 놓인다 (e) 놓을 수 없는 칸에서는 미리보기가 빨갛게 보인다 | 수동(Unity Editor) | 확인 |

## 6. 검증 데이터
Core(NUnit, 순수):
1. 한 번 놓기: 놓기 성공 → 도구가 `Select`, 방금 놓은 엔티티가 선택됨; 놓기 실패(점유 칸) → 도구 유지; 연속 모드 켬 → 도구 유지; `keepTool = true` → 도구 유지; 도구/에디터를 바꿔도 `RepeatPlacement` 유지.
2. `CancelOrDeselect`: 대기 중 링크 → 대기만 취소(도구/선택 유지); `Entity` 도구 → `Select`로, 선택 유지; `Select` + 선택 있음 → 선택 해제; 아무것도 없음 → 변화 없음; 한 번의 호출은 한 가지만 한다; 바닥 도구에서는 도구가 안 바뀐다.
3. 놓을 방향: 기본 `null`, `PlacementFacingAt`이 칸마다 자동 규칙 값(좁은 통로 90, 열린 칸 0), `RotatePlacement`가 그 값에서 0↔90, 놓으면 그 값이 저장됨, 같은 도구로 연속해서 놓는 동안 유지, 종류를 바꾸면 `null`로 초기화, 방향을 못 가지는 type은 `InvalidParam`/`null`.
4. `PlaceEntity` 방향 인자: `null` → 자동 규칙(기존 `Place_StoresTheAutoFacing_*` 시험 그대로 통과), 값 있음 → 그 값 저장, 허용 밖 type + 값 → `UnsupportedType`, 잘못된 값(45) → `InvalidParam`, 실패는 원자적(상태, `Revision`, undo 불변).
5. `CheckPlaceEntity`: `PlaceEntity`가 실패하는 모든 경우(없는 방, 허용 밖 type, 점유, 벽/구덩이, 시작/목표/링크 끝점, 리셋 기둥 인접, 엔티티 수 한도, 리셋 기둥 한도)에서 같은 `EditError`를 준다. 성공하는 경우 `None`. 호출이 상태를 바꾸지 않는다. (두 함수가 같은 결과를 내는지 표 기반으로 비교.)
6. 불변식: 놓기 방식과 방향은 솔버 결과, 비용, 증명에 영향이 없다(`entity-facing.md` §6-9와 같은 방식).

Unity:
- EditMode: 새 문구 키 집합과 `{n}` 개수 일치, `IEditorPointer.RepeatHeld` 가짜 구현이 모든 테스트 파일에 채워져 있음(컴파일).
- PlayMode: 문을 놓으면 도구가 `선택`이고 두 번째 클릭이 새 문을 놓지 않음; `연속` 토글/Ctrl(가짜 포인터 `RepeatHeld`)로 연속 놓기; Esc(`CancelPressedThisFrame`)의 두 단계; 미리보기(`View.PreviewVisible`, 미리보기의 type과 방향)가 가리키는 칸을 따라가고 놓을 수 없는 칸에서는 빨간 틴트(`PreviewTinted`)가 켜지며 `Select` 도구/UI 위에서는 숨겨짐; `R`이 놓을 방향을 돌리고 다음 클릭이 그 방향으로 놓음; 놓을 방향이 없을 때 `R`은 선택된 엔티티를 돌림(기존 `entity-facing` 시험 유지); 회전 버튼 가시성(a, b 조건).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 1회 놓기를 적용하는 도구 | `Entity`만 | `EditorToolController` |
| 연속 토글 기본값 | 꺼짐 | `RepeatPlacement` |
| 놓을 수 없는 칸의 미리보기 | 빨간 틴트(색값은 상수) | 미리보기 갱신 코드 |
| 터치에서 놓을 방향의 기준 칸 | 마지막으로 가리킨 칸, 없으면 자동 규칙 | `EditorBootstrap` |

## 8. Open Questions
없음. 결정 기록(2026-12-02): (1) 놓을 수 없는 칸의 미리보기는 숨기지 않고 빨간 틴트로 보인다. (2) 시작/목표 등 엔티티 이외 도구는 이번에 바꾸지 않는다.

## 9. 제약
- Core는 `UnityEngine` 참조 금지, 새 패키지 금지, 결정성 유지. 시험은 순수 NUnit(`Has.None.EqualTo` 규칙 포함).
- `Packages/manifest.json`, `*.asmdef`, `ProjectSettings/*.asset` 수정 없음.
- 연속 놓기를 가정한 기존 시험(`ToolKind.Entity`를 한 번 고르고 여러 번 놓는 곳)은 반복 모드를 켜거나 `SelectTool`을 다시 부르도록 고친다. 이는 설계가 바뀐 결과의 기대값 변경이므로 **커밋 메시지에 이 명세를 이유로 적는다**(`CLAUDE.md` 검증자 무결성). 시험을 지우거나 약하게 만들지 않는다.
- 새 `IEditorPointer` 멤버(`RepeatHeld`)는 모든 구현(실제 + 시험용 가짜 6곳)이 채운다.
- 새 에디터 문구는 `UiTextEnEditor`/`UiTextKoEditor`에 같이 추가한다. 새 Unity 코드에 `DungeonSolver|PuzzleModel|DungeonValidator|DungeonCosts|TryDebit|.Credit(` 문자열을 주석에도 쓰지 않는다. 시각 오브젝트는 `ArtManifest.Create`로만 만든다.
- 미리보기는 반투명을 쓰지 않는다. 투명 재질이나 셰이더를 건드리지 않는다. 빨간 틴트는 인스턴스 속성으로만 적용하고 재질 에셋은 수정하지 않는다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `cfe3186`(docs), `621c499`(feat: 엔티티 한 번 놓기와 커서 미리보기)
- 대화 모드 작업이라 `/goal`은 쓰지 않는다. GO 후 단계: ① Core(`CheckPlaceEntity`, `PlaceEntity` 방향 인자, 1회 놓기와 연속 모드, `CancelOrDeselect`, 놓을 방향, 기존 시험 고침, 신규 시험) → 사용자 확인 → ② Unity(`RepeatHeld`, `연속` 버튼, Esc 연결, 미리보기, 회전 대상, 문구, 시험) → 사람 점검.
