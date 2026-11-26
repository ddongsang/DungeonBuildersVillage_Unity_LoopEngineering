# M5.2 방 이동/교환 UI (명세 초안)

> 상태: 초안, 사람 검토 대기. 코드는 아직 변경하지 않았다. **[임시]** 표시는 사람이 확정하지 않은 가정이다.

## 1. 목적
M5.1에서 방을 놓은 뒤에는 슬롯을 바꿀 수 없다(Core `DungeonEditor.SetRoomLayout`은 있으나 UI 없음). 잘못 놓은 방을 지우고 다시 만들면 방 안의 내용과 연결이 사라진다. 에디터에서 방을 다른 빈 슬롯으로 옮기거나, 이미 방이 있는 슬롯과 자리를 바꿀 수 있게 한다.

## 2. 범위
- 포함: 미니맵에서 "방 이동 모드"로 활성 방을 빈 슬롯으로 옮기기, 다른 방을 누르면 두 방 교환, 실행 취소/다시 실행, 상태 메시지.
- 제외: 방 프리셋(별도 마일스톤), 드래그로 옮기기, 터치용 별도 버튼 배치.
- Core: 빈 슬롯 이동은 기존 `SetRoomLayout`을 쓴다. 교환은 새 명령 `SwapRoomLayouts`가 필요하다(§4). `layout`은 에디터/미니맵 전용이라 플레이, 솔버, 비용, 증명에 영향이 없다(`m5-1-editor-ux.md` §4.1).

## 3. 동작 [임시]
기존 "방 추가 모드"와 같은 방식으로 맞춘다(배우기 쉽고 코드 재사용).
1. 액션 버튼 `Move Room`을 `Add Room` 옆에 추가한다. 누르면 이동 모드가 켜진다(다시 누르거나 `Esc`로 취소).
2. 이동 모드에서 미니맵에 빈 슬롯(+)이 보인다. 후보 범위는 방 추가 모드와 같다(기존 방에서 맨해튼 `EmptySlotReach`=3 이내). **이동할 방 자신의 슬롯은 후보에서 빠진다.**
3. 이동 모드에서는 미니맵의 다른 방 사각형이 "교환 대상"으로 눌린다(평소의 방 전환 동작을 대신함). 활성 방 자신을 누르면 아무 일도 없다. 평소 모드의 방 사각형 클릭은 그대로 방 전환이다.
4. 빈 슬롯을 누르면 활성 방이 그 슬롯으로 이동하고, 다른 방을 누르면 활성 방과 그 방이 자리를 바꾼다. 어느 쪽이든 모드가 끝난다. 활성 방은 그대로이며 카메라 초점이 이동한 방으로 따라간다.
5. 방이 1개뿐이어도 옮길 수 있다(교환 대상은 없고 빈 슬롯으로만).
6. 이동 모드와 방 추가 모드는 동시에 켜지지 않는다(하나를 켜면 다른 하나가 꺼진다).
7. 테스트 플레이 진입, 초안/저장본 불러오기(편집기 교체)로 이동 모드는 꺼진다. `Esc`로도 꺼진다. `Room <`/`Room >` 버튼은 이동 모드를 유지한 채 활성 방만 바꾼다(방 추가 모드와 같은 동작).
8. 빈 슬롯 후보도 교환 대상 방도 없으면 메시지로 알리고 모드를 켜지 않는다.
9. 실패(`InvalidLayout`, `UnknownRoom`)는 기존 `Report`로 메시지를 보이고 모드는 유지한다. UI는 빈 슬롯 버튼을 `SetRoomLayout`에, 방 버튼을 `SwapRoomLayouts`에만 연결하므로 정상 조작으로는 `Occupied`가 나오지 않는다(`Occupied`는 Core 방어선으로 남고, 점유된 슬롯으로 `SetRoomLayout`/`AddRoom`을 부르면 계속 거절한다).

## 4. 구현 지점 (예정)
- **Core `DungeonEditor.SwapRoomLayouts(roomIdA, roomIdB)`**: 두 방의 `Layout`을 맞바꾼다. 알 수 없는 방 id(null 포함)는 `UnknownRoom`, 같은 방이면 상태 변화 없는 성공(no-op, 실행 취소 기록 없음). 한 번의 `Commit()`으로 실행 취소 한 단계, 실패는 원자적(상태 불변). 편집기 불변식(모든 방이 서로 다른 범위 안 슬롯)은 교환이 보존한다. `EditError`는 새로 추가하지 않는다.
- `EditorBootstrap`: `MoveRoomMode`, `ToggleMoveRoomMode()`, `CancelMoveRoomMode()`, `MoveRoomToSlot(x, y)`, `SwapWithRoom(roomId)`. `AddRoomMode`가 쓰이는 곳(Esc, 방 전환, 불러오기 등 5곳)에서 함께 해제.
- `MinimapLayout.Build`: `showEmptySlots`가 켜진 경우 활성 방의 현재 슬롯을 빈 슬롯 후보에서 뺀다(제외할 방 id를 받음). `StructureKey`와 `EditorBootstrap`의 재구성 키에 이동 모드를 포함한다.
- `EditorMinimap.Rebuild`: 슬롯 버튼은 모드에 따라 `AddRoomAtSlot` 또는 `MoveRoomToSlot`, 방 버튼은 이동 모드에서 `SwapWithRoom`으로 연결.
- `EditorUi`: 액션 버튼 추가. 라벨은 영문(UI 라벨 언어는 미정 항목이라 기존 관례를 따른다).

## 5. 테스트
- Core (`LayoutTests`): `SwapRoomLayouts` 성공(슬롯 맞바꿈, 방 내용/연결 불변), 같은 방 no-op, 알 수 없는 방/null 원자적 실패, 실행 취소/다시 실행이 한 단계, 교환 후 `LayoutOutOfRange`/`DuplicateRoomLayout` 없음. 기존 `DungeonEditorTests` 무작위 편집 테스트에 새 명령을 추가해 불변식을 확인한다. 기존 `SetRoomLayout_*`은 계속 통과해야 한다.
- 순수 로직 NUnit: `MinimapLayout.Build`가 활성 방 슬롯을 후보에서 빼는지, 후보 범위가 추가 모드와 같은지.
- PlayMode: 이동 모드 켜기 → `InvokeSlotButton` → 슬롯 변경, `InvokeRoomButton` → 두 방 교환, 실행 취소로 한 번에 원복, 모드 상호 배타, 방 전환/삭제 때 모드 해제, 후보 없음 메시지(방 1개 + 빈 슬롯 없음일 때만).

## 6. 완료 조건
1. `test-core.ps1` 통과(새 Core/순수 로직 테스트 포함).
2. `test-unity.ps1` EditMode, PlayMode 통과(새 시나리오 포함).
3. 순수성/Unity 규칙 복제 점검 출력 없음(CLAUDE.md의 점검 패턴).
4. 사람이 에디터에서 직접 점검: 방을 옮기고, 교환하고, 취소하고, 실행 취소하고, 연결선/라벨이 따라오는지 확인.

## 7. 사람이 정할 것
- Q1. 방식은 "모드 + 슬롯/방 클릭"(위, 방 추가와 같은 방식)으로 가도 되는가? 대안은 방 사각형을 드래그해 놓기(터치에서는 미니맵 드래그와 겹쳐 충돌 위험).
