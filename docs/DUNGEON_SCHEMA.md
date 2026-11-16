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
- `entities`: 위치와 `type`을 가진 오브젝트. 종류는 코드의 닫힌 목록(열거)이고, 모르는 `type`은 거부한다.
- 엔티티 `id`는 방 안이 아니라 **던전 전체에서 유일**하다(스위치가 다른 방의 엔티티를 가리킬 수 있도록).
- `params`는 type별로 허용되는 필드가 정해져 있다(§2.3).
- `cost`/`upkeep`은 **파일에 저장하지 않는다**(항상 계산한다).

## 2. 검증 규칙 (Validator)

### 2.1 읽기(직렬화) 단계 — 파일을 데이터로 바꾸는 중에 검사
- 모르는 필드, 모르는 `type` 문자열 → 거부(조용히 무시하지 않는다).
- 파일 크기 ≤ 256 KB **[임시]**. (읽기 전에 봐야 하므로 Validator가 아니라 여기서 검사한다.)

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
- 한도 **[임시]**: 방 ≤ 30 → `TooManyRooms`, 방당 엔티티 ≤ 100 → `TooManyEntities`, 방 크기 ≤ 16×12 → `RoomTooLarge`, 이름 ≤ 40자 → `NameTooLong`

### 2.3 엔티티 params 규칙
- `door_locked`: `lock`이 필수이고 `key_small` 또는 `key_boss`여야 한다 → `InvalidLockParam`
- `switch`: `targets`가 필수이고 1개 이상이며, 각 대상은 존재하는 `door_switch` 엔티티여야 한다 → `InvalidTargetsParam` (없는 id는 `UnknownEntityReference`)
- 위에서 허용하지 않은 필드, 그리고 다른 type의 `params` → `ParamsNotAllowed`
- 스위치와 연동되는 블록 type이 생기면 이 규칙의 대상 목록에 그때 추가한다.

- 모든 규칙은 샘플 파일(정상/비정상)로 테스트한다. 비정상 샘플은 각각 의도한 오류 코드를 낸다.

## 3. 솔버 상태 모델
상태 = (방, 위치, 보유 열쇠 집합, 스위치/문 상태, 보유 아이템, 밀린 블록 위치, 제거된 적).
- 너비 우선 탐색, **방문 상태 해시로 중복 제거**, 상태 수 상한/타임아웃 **[임시]**을 두고 초과하면 "판정 불가"를 반환(불가능으로 오판하지 않는다).
- 결과: `Solvable(경로)` / `Unsolvable(사유)` / `Unknown(상한 초과)`.
- 전투는 이산 시간 그리드를 가정 **[임시]**(`GDD.md` §5).
- 솔버는 결정적이어야 한다(같은 입력 → 같은 결과/같은 경로).

## 4. 샘플 던전 모음
`Assets/Tests/Core/Samples/` 에 파일로 둔다. 해결 가능 5+, 해결 불가 5+, 불가 사유 라벨(데드락 열쇠, 도달 불가 출구, 순환 의존 스위치 등). 솔버를 고칠 때마다 전체가 회귀 테스트다.
