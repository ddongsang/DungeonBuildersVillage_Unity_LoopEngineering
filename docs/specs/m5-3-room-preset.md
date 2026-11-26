# M5.3 방 프리셋 — 구현 명세 (초안 3)

> 상태: 초안 2, 사람 검토 대기 · 마지막 업데이트: 2026-11-26. 코드는 아직 변경하지 않았다. **[임시]** 표시는 사람이 확정하지 않은 가정이다.
> 초안 1에서 바뀐 것(2026-11-26 사람 결정): (1) 사용자 프리셋 저장을 이번 범위에 포함, (2) 기존 방에 덮어쓰기를 이번 범위에 포함하되 덮어쓸 수 없는 조건을 둔다, (4) 새 오류 코드를 추가한다. §8에 남은 질문이 있다.

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나 [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 명령 출력 또는 사람 점검으로 판정된다 (§5)
- [x] (c) 검증 데이터(프리셋 불변식)가 정의돼 있다 (§6)

## 1. 목적
방을 추가할 때마다 열쇠, 문, 스위치를 칸마다 손으로 놓아야 한다. 자주 쓰는 방 구성을 **프리셋**으로 두고, (a) 새 방을 프리셋으로 만들거나 (b) 기존 방을 프리셋으로 바꾸거나 (c) 지금 방을 프리셋으로 저장할 수 있게 한다.

## 2. 범위
- **포함**: 내장 프리셋 목록, 사용자 프리셋 저장/불러오기/삭제, 프리셋으로 방 추가, 프리셋으로 기존 방 덮어쓰기(제약 있음), 프리셋 선택 UI, 프리셋 파일 검증(신뢰하지 않는 입력), 실행 취소 한 단계.
- **범위 밖**: 프리셋 공유/import/export(파일을 다른 사람과 주고받는 기능), 프리셋 이름 바꾸기와 이름 입력 UI(썸네일이 이름을 대신한다), 방 복사, 방 크기 변경, 던전 전체 템플릿, 새 기믹, 새 패키지, `Packages/manifest.json`/asmdef/`ProjectSettings` 수정, 씬/프리팹 YAML 직접 편집.
- `layout`은 에디터/미니맵 전용이라 플레이, 솔버, 비용, 증명에 영향이 없다. 프리셋은 그 위에서 동작하고 던전 파일에는 프리셋 흔적이 남지 않는다(`schemaVersion` 변경 없음, 던전 스키마 변경 없음).

## 3. 기준 문서
- `docs/specs/DUNGEON_SCHEMA.md` §1(방/엔티티 형식), §2(읽기/검증 규칙)
- `docs/specs/_archive/m5-1-editor-ux.md`, `m5-2-room-move.md`(방 추가 모드, 모드 상호 배타)
- `docs/design/ECONOMY.md` §3(비용). 프리셋 자체는 비용이 없고 안에 든 엔티티가 평소대로 저장 때 청구된다.
- `docs/decisions.md` 2026-11-23 항목(프리셋은 별도 마일스톤)

## 4. 규칙과 모델

### 4.1 프리셋이란
프리셋 = **방 하나의 내용물 틀**: 크기, 타일, 엔티티(방 안 좌표), 같은 방 안의 스위치 대상.

**프리셋에 넣지 않는 것**: 시작점, 출구, 링크(방 사이 연결), 다른 방 엔티티를 가리키는 스위치 대상. 방 사이 관계는 던전마다 달라서 프리셋이 정할 수 없다.

### 4.2 타입 (`Core/Dungeon/Edit`)
- `RoomPreset { Id, W, H, Tiles, Entities(LocalId, Type, X, Y, Lock, TargetLocalIds), IsBuiltIn }`
- 내장: `RoomPresets.BuiltIn`(코드 상수, 순서 고정, 내용은 사람 소유). 사용자: `IPresetStorage`(§4.5)에서 읽는다.
- 프리셋 검증기 `RoomPresetValidator`: 한 방이 편집기 불변식을 만족하는지를 방 하나만으로 판정한다(§4.3 목록). 내장, 사용자 저장본, 파일에서 읽은 것 모두 같은 검증기를 통과해야 쓸 수 있다.
- Core 순수 코드(`UnityEngine` 없음, 시간/난수 없음, 결정적).

### 4.3 프리셋 검증 규칙 (`RoomPresetValidator`)
크기가 한도 안(`MinRoomSize`~`MaxRoomWidth/Height`), `Tiles`가 크기와 일치하고 모르는 문자 없음, 엔티티는 지원 팔레트 타입만(`EditorPalette`), 바닥 칸 위, 서로 겹침 없음, 엔티티 ≤ `MaxEntitiesPerRoom`, `block_reset` ≤ 1, 기둥-블록 인접 금지, 스위치 대상은 같은 프리셋의 `door_switch`, `door_locked`의 `lock`은 알려진 이름, `LocalId` 유일, 시작/출구/링크 정보가 없음. 오류는 구조화된 목록(코드 + 경로)으로 돌려주고 예외를 던지지 않는다.

### 4.4 Core 편집 명령
공통: 한 번의 `Commit()`으로 실행 취소 한 단계, 실패는 원자적(상태 불변), 새 엔티티 id는 던전 전체에서 유일하도록 `e` + 번호로 프리셋에 적힌 순서대로 매긴다(결정적), 스위치 대상은 `LocalId`를 새 id로 바꿔 채운다. **스위치-도어 자동 연결은 쓰지 않는다**(다른 방의 짝 없는 스위치를 건드리지 않기 위함).

1. `AddRoomFromPreset(RoomPreset preset, int slotX, int slotY)` / 슬롯 생략형(기본 슬롯은 `AddRoom(w, h)`와 같은 규칙). 새 방 id는 `InsertRoom`과 같은 방식.
2. `ApplyPresetToRoom(string roomId, RoomPreset preset)`: 기존 방의 크기, 타일, 엔티티를 프리셋 내용으로 **통째로 바꾼다**. 방 id와 `layout`(슬롯)은 유지. 방의 옛 엔티티는 모두 제거된다. 아래 **덮어쓰기 제약**을 먼저 검사한다.
3. `CapturePreset(string roomId, string presetId, string name)`: 방을 프리셋 값으로 만들어 돌려준다(편집기 상태는 안 바뀐다, 읽기 전용). 시작/출구/링크는 담지 않고, 방 밖을 가리키는 스위치 대상은 뺀다. 결과는 `RoomPresetValidator`를 통과해야 하며 실패하면 저장하지 않는다(§4.3 규칙을 어기는 방은 편집기 불변식 때문에 정상적으로는 생기지 않는다. 방어선).

**덮어쓰기 제약** (4.1의 "넣지 않는 것"과 같은 기준: 방 밖과의 관계가 있는 방은 덮어쓰지 못한다). 아래 중 하나라도 있으면 `ApplyPresetToRoom`은 거절한다.
| 조건 | 오류 |
|---|---|
| 방에 시작점 또는 출구가 있음 | `RoomHasStartOrGoal`(기존 코드 재사용) |
| 방 안의 칸이 링크 끝점으로 쓰임 | `RoomHasLinks`(신규) |
| 이 방의 스위치가 다른 방 엔티티를 가리키거나, 다른 방의 스위치가 이 방의 엔티티를 가리킴 | `RoomHasExternalTargets`(신규) |
사용자는 시작/출구/링크/외부 대상을 먼저 지우면 덮어쓸 수 있다(메시지에 이유를 보인다). 방 크기가 바뀌어도 링크가 없으니 좌표가 깨지는 일은 없다.

### 4.5 사용자 프리셋 저장소
- Core: `IPresetStorage { TryWrite(key, json), TryRead(key, out json), List(), Delete(key) }`와 메모리 구현(테스트용). 키는 기존 `StorageKey.IsValid`를 쓴다(경로 이탈 방어). 구현은 예외 대신 `false`.
- Unity: `FilePresetStorage` → `{persistentDataPath}/dungeons/presets/dbv_{key}.json`(`FileDungeonStorage`와 같은 방식: 임시 파일에 쓴 뒤 교체, 접두사 `dbv_`).
- 파일 형식(JSON): `{ "schemaVersion": 1, "id": "...", "size": {w,h}, "tiles": [...], "entities": [{id,type,pos,params}] }`. 방 형식(`DUNGEON_SCHEMA.md` §1)과 같은 필드/규칙을 쓰고 **읽기 규칙은 던전과 같다**(표준 JSON만, 모르는 필드 거부, 형 불일치 거부, 중복 키 거부, 깊이/크기 한도). 읽기 로직은 기존 방 읽기 코드를 재사용하고 복제하지 않는다. 읽은 뒤 `RoomPresetValidator`로 검증하고, 하나라도 실패한 파일은 **목록에서 건너뛴다**(오류는 로그만).
- 한도 [임시]: 파일 ≤ 64 KB, 사용자 프리셋 ≤ 30개. 한도에 닿으면 저장을 거절하고 메시지로 알린다.
- **프리셋에는 이름이 없다.** 이름 입력 UI를 만들지 않고, 화면에서도 이름을 보이지 않는다. 프리셋은 **썸네일(§4.7)로 알아본다**. 사용자 프리셋의 id는 자동으로 `u1`, `u2`…이고 내부 식별용이다. 파일에도 `name` 필드가 없다.
- 삭제: 사용자 프리셋만 삭제할 수 있다(내장은 삭제 불가). 삭제 전에 확인 대화창을 띄운다(§4.7).

### 4.6 내장 프리셋 [임시]
작게 시작한다. 크기/배치는 모두 [임시]. 모든 방은 테두리가 벽이다. 아래 "설명"은 이 문서용이고 코드/화면에는 없다.
| id | 설명 | 크기 | 내용 |
|---|---|---|---|
| `empty` | 빈 방 | 11x8 | 기존 `AddRoom`과 동일(타일만) |
| `key_door` | 열쇠와 잠긴 문 | 9x7 | 열쇠 1개 + 잠긴 문 1개(`key_small`) |
| `switch_door` | 스위치와 문 | 9x7 | 스위치 1개 + 대상 `door_switch` 1개 |
| `push_block` | 밀기 블록 | 9x7 | 밀기 블록 1개 + 리셋 기둥 1개(인접 금지 준수) |
| `guard` | 경비 방 | 9x7 | 기본 몬스터 2개 |
세부 좌표는 구현 때 §4.3 검증기를 통과하도록 정하고 이 표에 채운다.

### 4.7 UI (Unity `EditorBootstrap`, `EditorMinimap`, `EditorUi`)
1. **프리셋 선택 팝업**: 현재 선택(기본 `empty`)의 썸네일을 보여 주는 버튼이 `Add Room` 옆에 있고, 누르면 그 곁에 **팝업 패널**이 열린다(화면을 덮지 않는 작은 패널, 바깥을 누르거나 `Esc`로 닫힘). 패널 위쪽에 탭 `Built-in` / `Custom`이 있고 탭마다 썸네일 격자(스크롤)를 보여 준다. 썸네일을 누르면 선택되고 패널이 닫힌다. `Custom` 탭의 각 썸네일에는 삭제 버튼(작은 `x`)이 있고, 비어 있으면 안내 문구를 보인다. 마지막으로 연 탭은 편집기 교체 전까지 기억한다.
2. **새 방 추가**: `Add Room`(슬롯 자동)과 방 추가 모드의 + 슬롯 클릭이 선택된 프리셋을 쓴다. 메시지 `Add room (preset)`.
3. **덮어쓰기**: 액션 버튼 `Apply Preset`이 활성 방에 선택된 프리셋을 적용한다. 제약에 걸리면 대화창 없이 이유를 메시지로 보인다(`Room has start/goal`, `Room has links`, `Room has outside switch targets`). 제약이 없으면 **확인 대화창**(아래 6번)이 뜨고 `Overwrite`를 눌러야 적용된다.
4. **저장**: 액션 버튼 `Save as Preset`이 활성 방을 사용자 프리셋으로 저장한다. 저장 후 `Custom` 탭에 나타나고 그 프리셋이 선택된다.
5. **썸네일**: 프리셋의 모양을 작은 이미지로 보여 준다. 칸마다 색 한 점(벽, 바닥, 열쇠, 문, 스위치, 블록, 몬스터 등)을 찍은 격자이고, 이미지 파일을 쓰지 않는다(아트 규칙 준수: 에이전트가 이미지를 만들거나 받지 않는다).
   - Core `PresetThumbnail.Build(preset)`이 칸 종류 격자(`ThumbCell` 열거: Wall, Floor, Key, Door, Switch, Block, Reset, Enemy, Boss, 그 외 Object)를 돌려준다. 순수 로직이고 결정적이라 단위 시험이 된다.
   - Unity는 격자를 `Texture2D`(칸당 4픽셀 [임시], 점 필터)로 그려 UI에 올린다. 색은 모두 `ArtManifest` ID(`thumb.wall` 등)로 참조한다. 같은 프리셋의 텍스처는 캐시하고 프리셋이 바뀌거나 삭제되면 파괴한다(`OnDisable`).
   - 썸네일은 파일에 저장하지 않고 항상 프리셋 데이터에서 만든다(데이터와 어긋날 수 없음).
   - 이름 글씨는 쓰지 않는다. 썸네일만 보인다.
6. **확인 대화창(`ConfirmDialog`)**: 화면 가운데에 뜨는 작은 모달 대화창이다. 제목, 한두 줄 설명, 버튼 두 개(`Cancel`, 실행 버튼)를 가진다. 뒤쪽 입력(편집, 카메라, 단축키)은 대화창이 떠 있는 동안 막고, `Esc`는 취소다. 재사용 가능한 한 개의 컴포넌트로 만들어 아래 둘에 쓴다.
   - 덮어쓰기: `Overwrite this room with the selected preset?` + 선택된 프리셋 썸네일 + 실행 버튼 `Overwrite`.
   - 사용자 프리셋 삭제: `Delete this preset? This cannot be undone.` + 그 프리셋 썸네일 + 실행 버튼 `Delete`.
   - 대화창이 뜬 동안 이동/방 추가 모드는 유지하고 프리셋 팝업은 닫힌다. 편집기 교체, 테스트 플레이 진입 때는 자동으로 취소로 닫는다.
5. 선택된 프리셋은 `EditorBootstrap` 필드로만 들고 던전 파일에는 저장하지 않는다. 편집기 교체(불러오기)로 `empty`로 돌아간다.
6. 모드 관계: 이동 모드를 켜면 방 추가 모드가 꺼지는 규칙은 그대로. 프리셋 선택은 설정이라 영향받지 않는다.

### 4.8 새 오류 코드
`EditError`에 추가: `UnknownPreset`(프리셋 id가 없음/null), `InvalidPreset`(프리셋이 검증을 통과하지 못함: 내장 오타나 파일 손상이 런타임에 들어온 경우의 방어선), `RoomHasLinks`, `RoomHasExternalTargets`. 그 외는 기존 코드(`TooManyRooms`, `InvalidLayout`, `Occupied`, `UnknownRoom`, `RoomHasStartOrGoal`)를 쓴다. 코드를 센다/나열하는 기존 테스트가 있으면 기대값이 늘어나므로 변경 사유를 커밋 메시지에 적는다.

## 5. 완료 조건
| # | 조건 | 판정 | 기대 |
|---|---|---|---|
| 1 | Core 테스트 | `powershell -File scripts/test-core.ps1` | 실패 0, 기존 657개 + 새 테스트 통과 |
| 2 | Unity EditMode | `powershell -File scripts/test-unity.ps1` | exit 0, 실패 0 |
| 3 | Unity PlayMode | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | exit 0, `total` 확인(0이면 실패로 본다) |
| 4 | 순수성/Unity 규칙 복제 점검 | CLAUDE.md의 점검 패턴 | 출력 없음 |
| 5 | 기존 테스트 기대값 불변 | `git diff` 검토 | 기대값 변경 없음(추가만, 오류 코드 개수 테스트는 사유 기재) |
| 6 | 사람 점검 | 에디터에서 직접 | 내장 5종 추가/덮어쓰기, 지금 방 저장 → 새 방 추가, 삭제, 제약에 걸리는 방 거절, 실행 취소/저장/불러오기/테스트 플레이 이상 없음 |

## 6. 검증 데이터 (테스트)
- **프리셋 불변식(내장 전체 반복)**: `RoomPresetValidator` 통과, 빈 던전에 적용한 뒤 `CheckInvariants` 통과.
- **검증기 거절**(각각 별도 케이스): 크기 범위 밖, 타일 크기 불일치, 모르는 타일 문자, 벽 위 엔티티, 겹침, 엔티티 100개 초과, `block_reset` 2개, 기둥-블록 인접, 바깥/존재하지 않는 스위치 대상, 스위치가 `door_switch`가 아닌 것을 가리킴, `LocalId` 중복, 모르는 `lock`, 모르는 type.
- `AddRoomFromPreset`: 방/엔티티 수, 새 엔티티 id 던전 전체 유일, 스위치 대상 매핑, `empty` 결과가 `AddRoom(11, 8)`과 동일, 실패 원자성(알 수 없는 프리셋/null → `UnknownPreset`, 검증 실패 → `InvalidPreset`, 점유/범위 밖/방 수 한도), 실행 취소/다시 실행 한 단계, 같은 입력 두 번 적용 시 id 규칙 결정적.
- **자동 연결 비간섭**: 다른 방에 짝 없는 스위치가 있는 던전에 `switch_door` 적용 시 기존 스위치 대상이 바뀌지 않는다.
- `ApplyPresetToRoom`: 성공(크기, 타일, 엔티티 교체, 방 id와 슬롯 유지, 옛 엔티티 id가 사라짐), 제약 3종 각각 거절(시작, 출구, 링크, 이 방 스위치가 외부를 가리킴, 외부 스위치가 이 방을 가리킴)과 상태 불변, 제약을 지운 뒤에는 성공, 실행 취소로 한 번에 원복.
- `CapturePreset`: 시작/출구/링크가 빠짐, 외부 대상이 빠짐, 결과가 검증기 통과, 편집기 상태 불변, 캡처한 프리셋을 새 방으로 적용하면 원래 방과 타일/엔티티 구성이 같다(id 제외).
- **프리셋 파일(신뢰하지 않는 입력)**: 정상 왕복(캡처 → 쓰기 → 읽기 → 같은 프리셋), 파일 크기 한도 초과, 잘린 JSON, 모르는 필드, 형 불일치, 중복 키, 후행 쉼표, 깊이 초과, `StorageKey` 위반 키, 검증 실패 파일은 목록에서 빠짐. 읽기는 어떤 입력에도 예외를 던지지 않는다(기존 읽기 퍼징 방식).
- 저장소: 한도(30개) 도달 거절, 삭제, 쓰기 실패 주입(`FailWrites`) 시 메시지.
- 기존 무작위 편집 테스트(`DungeonEditorTests`)에 새 명령(추가/덮어쓰기)을 넣어 불변식을 확인한다.
- **썸네일(순수 로직)**: `PresetThumbnail.Build`가 모든 내장 프리셋에서 크기 W x H, 테두리가 전부 Wall, 엔티티 칸이 해당 종류, 같은 입력은 같은 결과. Unity: 텍스처 크기, 같은 프리셋 캐시 재사용, 삭제/`OnDisable` 때 해제.
- PlayMode(UI는 `InvokeXxx` 훅으로 시험, 아래는 모두 훅이 필요): 팝업 열기/탭 전환/선택, `Built-in`과 `Custom`이 서로 다른 목록, `Add Room`과 + 슬롯이 선택 프리셋을 씀, `Apply Preset`의 제약 메시지(대화창 없음)와 확인 대화창(`Cancel`이면 변화 없음, `Overwrite`면 적용, 대화창 중 입력 차단), `Save as Preset` 후 `Custom` 탭에 나타남, 삭제 대화창(`Cancel`/`Delete`), 실행 취소 원복, 편집기 교체 시 `empty`로 복귀와 대화창 자동 취소.

## 7. [임시] 값
| 값 | 현재 | 위치 |
|---|---|---|
| 내장 프리셋 목록(크기, 좌표) | §4.6 | `Core/Dungeon/Edit/RoomPresets.cs` |
| 프리셋 파일 크기 한도 / 개수 한도 | 64 KB / 30 | `DungeonLimits` 또는 프리셋 상수 |
| 사용자 프리셋 자동 id | `uN` | `EditorBootstrap` |
| 썸네일 칸당 픽셀 / 종류별 색 | 4 / ArtManifest `thumb.*` | `ArtManifest`, `PresetThumbnailView` |
| 확인 대화창 문구 | §4.7 6번 | `ConfirmDialog` 호출부 |

## 8. Open Questions (사람이 정할 것)
> 이 항목이 비어야 구현에 들어간다.
없음.

> 확정(2026-11-26): 팝업 + 탭(`Built-in`/`Custom`), 프리셋에 이름 없음(썸네일만), 삭제와 덮어쓰기 모두 확인 대화창, 썸네일 크기/색은 [임시]로 시작해 구현 후 사람 점검.
