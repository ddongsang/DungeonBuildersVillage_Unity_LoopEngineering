# DUNGEON_SCHEMA — 던전 데이터 v1 (초안)

> 모든 한도 수치는 **[임시]**. 이 파일은 외부에서 온 파일도 포함해 **신뢰하지 않는 입력**이다.

## 1. 형식 예시
```json
{
  "schemaVersion": 1,
  "id": "uuid-string",
  "name": "첫 번째 던전",
  "author": { "id": "user-id", "name": "표시 이름" },
  "rooms": [
    {
      "id": "r1",
      "size": { "w": 11, "h": 8 },
      "layout": { "x": 0, "y": 0 },
      "tiles": [
        "###########",
        "#.........#",
        "#.........#",
        "###########"
      ],
      "entities": [
        { "id": "e1", "type": "key_small", "pos": [3, 2] },
        { "id": "e2", "type": "door_locked", "pos": [10, 4], "params": { "lock": "key_small" } },
        { "id": "e3", "type": "switch", "pos": [5, 5], "params": { "targets": ["e4"] } },
        { "id": "e4", "type": "door_switch", "pos": [0, 4] }
      ]
    }
  ],
  "links": [
    { "from": { "room": "r1", "pos": [10, 4] }, "to": { "room": "r2", "pos": [1, 4] } }
  ],
  "start": { "room": "r1", "pos": [1, 1] },
  "goal": { "room": "r2", "pos": [5, 5], "type": "exit" }
}
```
- `tiles`: 문자 격자(`#` 벽, `.` 바닥, `~` 구덩이 등 범례는 코드의 단일 정의를 따른다). `size`와 정확히 일치해야 한다.
- `entities`: 위치와 `type`을 가진 오브젝트. 종류는 코드의 닫힌 목록(열거)이고, 모르는 `type`은 거부한다. v0 목록: `key_small`, `key_boss`, `door_locked`, `switch`, `door_switch`, `push_block`, `bomb_wall`, `item_bomb`(폭탄 획득, params 없음), `hook_point`(솔버 미지원), `enemy_basic`, `boss`, `block_reset`(밀기 블록 리셋 기둥, params 없음, 방당 1개, 바닥 칸 위에서 다른 엔티티/시작/목표/링크 끝점과 겹치지 않고 같은 방 밀기 블록의 초기 칸과 상하좌우로 인접하지 않음, 2026-11-24 추가).
- `facing`(엔티티의 선택 필드, 2026-12-02, `docs/specs/_archive/entity-facing.md`): 정수 `0`/`90`/`180`/`270`(도). **화면 전용**이라 플레이, 솔버, 비용, 클리어 증명에는 영향이 없다. 판 모양 type(`door_locked`, `door_switch`, `bomb_wall`)에만 허용하고(**[임시]**) 다른 type이면 `FacingNotAllowed`, 값이 위 넷이 아니면 `InvalidFacing`, 정수가 아니면 읽기 단계 `WrongFieldType`이다. 생략하면 "자동"(이웃 벽 규칙 `EntityFacing.Auto`)이다: 에디터는 새로 놓는 판 모양에 값을 저장하지만 옛 파일은 생략돼 있다. Writer는 있을 때만 `pos` 다음에 쓰므로 `facing`이 없는 던전의 `ContentHash`는 변하지 않는다. `schemaVersion`은 1 유지 **[임시]**(이 필드를 모르는 이전 빌드는 `UnknownField`로 거부한다).
- 엔티티 `id`는 방 안이 아니라 **던전 전체에서 유일**하다(스위치가 다른 방의 엔티티를 가리킬 수 있도록).
- `params`는 type별로 허용되는 필드가 정해져 있다(§2.3).
- 오류 코드 추가(§2.2): `InvalidFacing`, `FacingNotAllowed`.
- `links`: 방과 칸을 직접 가리키는 연결이라 방끼리 인접할 필요가 없다(멀리 떨어진 방, 다른 층으로도 연결 가능). 선택 필드 `oneWay`(불리언, 기본 `false`)가 `true`이면 `from`에서 `to`로만 갈 수 있다(낙하, 일방통행 문). 생략하면 양방향이다.
- `layout`(방의 선택 필드, M5.1): `{ "x": 정수, "y": 정수 }`, 에디터 월드 뷰와 미니맵의 **슬롯 좌표**다(방 한 개가 슬롯 한 칸, 방 크기와 무관). 플레이, 솔버, 비용, 클리어 증명에는 영향이 없다. 생략하면 유효하며(기존 파일 호환), 없는 방은 `DungeonLayout.Resolve`가 배열 순서대로 `(0,0)`부터 가로 5칸 줄바꿈의 행 우선으로 비어 있는 첫 슬롯에 자동 배치한다(원본 데이터는 바꾸지 않는다). Writer는 `layout`이 있으면 항상 쓴다(`size` 다음). `schemaVersion`은 1 유지 **[임시]**.
- `theme`(방의 선택 필드, 2026-12-16, `docs/specs/_archive/combat-and-look.md` §4.4): 문자열 `"stone"`(기본)/`"forest"`/`"water"`. **화면 전용**이라 플레이, 솔버, 비용, 클리어 증명에는 영향이 없다. 생략하면 석조다. Writer는 석조이면 쓰지 않고 그 밖에는 `layout` 다음(없으면 `size` 다음)에 쓰므로 기존 던전의 `ContentHash`는 변하지 않는다. 모르는 값은 `InvalidTheme`, 문자열이 아니면 읽기 단계 `WrongFieldType`. `schemaVersion`은 1 유지 **[임시]**(이 필드를 모르는 이전 빌드는 `UnknownField`로 거부한다). 방 프리셋 파일에도 같은 필드로 저장된다.
- 오류 코드 추가(§2.2): `InvalidTheme`.
- `cost`/`upkeep`은 **파일에 저장하지 않는다**(항상 계산한다).

## 2. 검증 규칙 (Validator)

### 2.1 읽기(직렬화) 단계 — 파일을 데이터로 바꾸는 중에 검사
읽기 오류는 `ReadErrorCode`와 경로를 가진 구조화된 목록으로 반환하고, 어떤 입력에도 예외를 던지지 않는다.
- 파일 크기 ≤ 256 KB **[임시]**, UTF-8 바이트 기준 → `FileTooLarge`. (읽기 전에 봐야 하므로 Validator가 아니라 여기서 검사한다.)
- **표준 JSON만 받는다** → 아니면 `InvalidJson`. 거부 대상: 후행 쉼표, 작은따옴표 문자열, 따옴표 없는 키, 주석, `NaN`/`Infinity`/범위를 넘는 수(`1e999`), 빈 원소(`[1,,2]`), 최상위 값 뒤의 추가 텍스트. 라이브러리가 관대하게 받아 주는 입력도 같은 규칙을 따른다.
- 중첩 깊이 ≤ 16 **[임시]**(최상위 객체가 1단계) → `DepthExceeded`.
- 최상위 값이 객체가 아님 → `NotAnObject`.
- 중복 키 → `DuplicateField`, 필수 필드 없음 → `MissingField`.
- 모르는 필드(모든 객체 수준, `params` 포함) → `UnknownField`, 모르는 엔티티 `type` → `UnknownEntityType`, 모르는 goal `type` → `UnknownGoalType`. 조용히 무시하지 않는다.
- 형이 다름 → `WrongFieldType`. 자동 변환은 없다(정수 칸에 소수/문자열/null/불리언, 문자열 칸에 숫자, `pos`가 정수 2개가 아닌 경우, `oneWay`가 불리언이 아닌 경우 등). 키는 대소문자를 구분한다.
- Validator는 Reader가 호출하지 않는다. 읽기 후 검증은 `DungeonLoader`가 잇는다.

### 2.2 구조 검증 (Validator) — 읽은 데이터에 대해 검사
아래 오류는 모두 코드와 위치(경로)를 가진 구조화된 목록으로 반환한다.
- 모르는 `schemaVersion` → `UnsupportedSchemaVersion`
- 필수 필드 누락(null) → `NullField`, 빈 `id` → `EmptyId`
- `id` 중복 → `DuplicateRoomId`, `DuplicateEntityId`
- 존재하지 않는 방/엔티티 참조 → `UnknownRoomReference`, `UnknownEntityReference`
- 범위 밖 좌표 → `PositionOutOfRange`
- 방 크기가 0 이하 → `InvalidRoomSize`
- `tiles` 행 수/길이가 `size`와 다름 → `TilesSizeMismatch`, 범례 밖 문자 → `UnknownTile`
- 모르는 엔티티 `type` → `UnknownEntityType`
- `layout` **[임시]**: `-64 ≤ x, y ≤ 64`을 벗어나면 `LayoutOutOfRange`, 서로 다른 방이 같은 슬롯이면 `DuplicateRoomLayout`. `layout` 안의 모르는 필드는 읽기 단계의 `UnknownField`, `x`/`y` 누락은 `MissingField`
- 한도 **[임시]**: 방 ≤ 30 → `TooManyRooms`, 방당 엔티티 ≤ 100 → `TooManyEntities`, 방 크기 ≤ 16×12 → `RoomTooLarge`, 이름 ≤ 40자 → `NameTooLong`

### 2.3 엔티티 params 규칙
- `door_locked`: `lock`이 필수이고 `key_small` 또는 `key_boss`여야 한다 → `InvalidLockParam`
- `switch`: `targets`가 필수이고 1개 이상이며, 각 대상은 존재하는 `door_switch` 엔티티여야 한다 → `InvalidTargetsParam` (없는 id는 `UnknownEntityReference`)
- 위에서 허용하지 않은 필드, 그리고 다른 type의 `params` → `ParamsNotAllowed`
- 색깔 문/블록 같은 연동 기믹이 추가되면 이 규칙의 대상 목록에 그때 추가한다.

- 모든 규칙은 샘플 파일(정상/비정상)로 테스트한다. 비정상 샘플은 각각 의도한 오류 코드를 낸다.

## 3. 솔버 상태 모델
솔버는 던전을 **퍼즐 레이어**로만 본다. 실제 플레이는 실시간이지만(`GDD.md` §5), 던전은 칸 단위로 설계되고 퍼즐 상태는 이산적이어서 칸 단위 도달 가능성은 같다고 본다. 액션 난이도는 검증하지 않는다.
상태 = (방, 위치, 소형 열쇠 개수, 보스 열쇠 보유, 눌린 스위치 집합, 폭탄 보유, 밀린 블록 위치, 처치한 적, 열린 문/부서진 벽).
- 규칙 v0 **[임시]**: 이동은 4방향 칸 단위. 소형 열쇠는 문을 열 때 1개 소모, 보스 열쇠는 소모되지 않는다. 스위치는 한 번 누르면 영구 활성. 구덩이는 통행 불가이고 블록도 못 들어간다. 블록은 한 칸씩만 밀 수 있고, 구덩이·링크 끝점·시작·목표 칸에는 들어갈 수 없다. 적은 처치 가능한 장애물이며 닿으면 제거되는 것으로 간주한다. 적은 블록 밀기와 링크 도착을 막지 않는다(블록은 살아 있는 적의 칸에도 들어갈 수 있고, 링크 도착 칸의 적은 처치된 것으로 본다. 2026-12-16 결정, `docs/specs/_archive/combat-and-look.md` §8-1). 실제 플레이에서 적의 생사는 전투 계층이 가지며 이 규칙의 처치는 화면에 반영하지 않는다(같은 명세 §4.3). 링크는 기본 양방향이고, 링크 끝점 칸에 들어가면 자동으로 반대편 끝점으로 이동하고(도착 칸에서는 다시 발동하지 않음), `oneWay` 링크는 `from`에서만 발동한다(도착 후 되돌아갈 수 없다). **상호작용(F)**: `block_reset`은 지나갈 수 없는 기둥이고 블록도 들어갈 수 없다. 플레이어가 기둥과 상하좌우로 인접해 있을 때 상호작용하면 그 방의 모든 `push_block`이 파일에 적힌 초기 위치로 동시에 돌아간다(바뀔 것이 없으면 행동이 아니다). 플레이어는 움직이지 않는다: 기둥이 블록의 초기 칸과 인접할 수 없어(검증) 플레이어가 돌아올 블록의 초기 칸에 서 있는 일이 없다. 솔버의 행동(`PlayAction`)은 4방향 이동과 상호작용이고 이웃 순서는 상호작용이 마지막이다(`docs/specs/_archive/m4-1-play-ux.md` §4.2).
- 너비 우선 탐색, **방문 상태 해시로 중복 제거**. 상태 수 상한을 판정 기준으로 쓰고(결정적), 타임아웃은 `IClock` 기반 보조 수단이다. 둘 다 **[임시]**. 초과하면 "판정 불가"를 반환한다(불가능으로 오판하지 않는다).
- 솔버가 모르는 엔티티(예: `hook_point`)가 있으면 `Unknown`을 반환한다.
- 결과: `Solvable(경로)` / `Unsolvable(사유)` / `Unknown(상한 초과 또는 미지원 기믹)`.
- 솔버는 결정적이어야 한다(같은 입력 → 같은 결과/같은 경로).

## 4. 샘플 던전 모음
`Assets/Tests/Core/Samples/` 에 파일로 둔다. 해결 가능 5+, 해결 불가 5+, 불가 사유 라벨(데드락 열쇠, 도달 불가 출구, 순환 의존 스위치 등). 솔버를 고칠 때마다 전체가 회귀 테스트다.
