# M6.3 아트 매핑 후보표 (명세 §8-7)

> 상태: 확정·구현됨 · 마지막 업데이트: 2026-12-02 · 최종 연결표는 §8. §1~§4의 후보표는 결정 당시 기록이다.
> 출처: `D:\Download\KayKit_*` (모두 CC0). 모델 이름은 zip 목록에서 읽은 것이고 **실제 크기와 모양은 반입 후 Unity에서 확인한다**(아래 §3).

## 1. 후보표
선택 열의 **추천**은 에이전트 의견이다. "없음"은 팩에 맞는 모델이 없다는 뜻이고, 그때는 지금 플레이스홀더를 유지한다.

| ArtManifest ID | 용도 | 후보 (팩/모델) | 추천 | 비고 |
|---|---|---|---|---|
| `tile.floor` | 바닥 칸 | Dungeon `floor_tile_small`, `floor_tile_large`, `floor_dirt_small_A` | `floor_tile_small` | 변형(`_broken_A/B`, `_weeds_A/B`)을 칸 좌표 해시로 섞으면 단조로움이 줄지만 §2 규칙(결정성)을 지켜야 한다 |
| `tile.wall` | 벽 칸(꽉 찬 블록) | Dungeon `pillar`, `column`, `wall_half` + `wall` 패널 | 확인 필요 | KayKit 벽은 **얇은 패널**이라 우리의 "벽 = 한 칸 블록"과 모양이 다르다. 선택지: (a) 벽 칸마다 기둥/`wall_half`를 세운다(단순) (b) 이웃 칸을 보고 변 쪽에 패널을 세운다(예쁘지만 인접 판정 로직이 필요) |
| `tile.wall` 낮은 변형 | 가까운 변의 낮은 벽 | Dungeon `wall_half`, `barrier_half` | `wall_half` | 지금 `NormalWallHeight`가 0.5라 잘 맞는다 |
| `tile.pit` | 구덩이 | Dungeon `floor_tile_big_grate_open`, `floor_tile_grate_open` | `floor_tile_grate_open` | 열린 격자 = 아래가 비어 보임 |
| `marker.start` | 시작 칸 표식 | Dungeon `floor_tile_small_decorated` | 플레이스홀더 유지 | 바닥 데칼이 필요한 것이라 모델이 어색하다 |
| `marker.goal` | 목표 칸 | Dungeon `stairs`, `stairs_narrow`, `chest` | `stairs` | 출구 느낌. 칸 크기에 맞는 변형 필요 |
| `player` | 플레이어 | Adventurers `Knight`, `Rogue`, `Rogue_Hooded`, `Mage`, `Barbarian`, `Ranger` | `Knight` | 리깅됨. 이동/대기 애니메이션은 Animations 팩 `Rig_Medium`(General, MovementBasic)을 쓰며 애니메이터 연결은 별도 작업(§3) |
| `entity.key_small` | 소형 열쇠 | Dungeon `key` | `key` | |
| `entity.key_boss` | 보스 열쇠 | Dungeon `keyring`, `key`(확대+색 변경 불가: 텍스처 1장) | `keyring` | |
| `entity.door_locked` | 잠긴 문 | Dungeon `wall_gated`, `wall_doorway` | `wall_gated` | 철창. 문 엔티티가 칸 하나라 패널 방향 처리 필요 |
| `entity.door_switch` | 스위치 문 | Dungeon `wall_archedwindow_gated`, `wall_corner_gated` | `wall_archedwindow_gated` | 잠긴 문과 한눈에 구분돼야 함(M4.1 §4.3) |
| `entity.switch` | 바닥 스위치 | 없음(`floor_tile_small_decorated`을 색만 다르게 쓰는 정도) | 없음 | 눌림 상태 변형도 없다 |
| `entity.push_block` | 미는 블록 | Dungeon `box_large`, `crates_stacked` | `box_large` | |
| `entity.bomb_wall` | 폭탄으로 부서지는 벽 | Dungeon `wall_cracked` | `wall_cracked` | 이름 그대로 균열 벽 |
| `entity.block_reset` | 블록 리셋 기둥 | Dungeon `column`, `pillar_decorated`, `torch_lit` | `pillar_decorated` | 일반 벽 기둥과 구분돼야 한다 |
| `entity.item_bomb` | 폭탄 아이템 | 없음(`barrel_small`이 가장 가까움) | 없음 | |
| `entity.hook_point` | 갈고리 지점(후속 기믹) | 없음 | 없음 | 후속이라 지금은 보류 |
| `entity.enemy_basic` | 기본 적 | Skeletons `Skeleton_Minion`, `Skeleton_Warrior`, `Skeleton_Rogue`, `Skeleton_Mage` | `Skeleton_Minion` | 무기/방패는 `assets/fbx`에 따로 있음 |
| `entity.boss` | 보스 | Skeletons `Skeleton_Warrior`(확대) 또는 `Skeleton_Mage` | `Skeleton_Warrior` | 확대 배율은 [임시] |
| `marker.link`, `marker.link_oneway` (+ beam) | 방 이동 포털 | 없음 | 플레이스홀더 유지 | 이펙트 성격. 후속에서 파티클 |
| `marker.cursor`, `marker.pending` | 에디터 커서/대기 표식 | 없음 | 플레이스홀더 유지 | 에디터 전용 데칼 |
| 장식(선택) | 던전 분위기 | Dungeon `torch_mounted`, `banner_*`, `barrel_*`, `candle_*` 등 | 이 마일스톤에서는 제외 | 장식은 규칙 데이터에 없으므로 새 개념이 필요하다 |

## 2. 반입 규칙 (제안)
- 한 폴더 `Assets/Art/KayKit/Dungeon/`(및 `Characters/`)에 **선택한 모델 fbx와 `dungeon_texture.png`만** 복사한다. Unity용 변형인 `fbx(unity)` 폴더 쪽을 쓴다.
- 모든 던전 모델이 텍스처 1장을 공유한다. 재질도 하나로 맞춘다.
- 변형을 섞는 방식(`floor_tile_small` + `_broken` 등)은 칸 좌표로 정해야 하고 난수는 쓰지 않는다(재현성). 이번 마일스톤에서는 변형 없이 한 모델만 쓰는 쪽을 권장한다.
- 에이전트는 프리팹을 YAML로 편집하지 않는다. 모델 → 프리팹 변환과 `ArtManifest` 연결은 Editor 스크립트 또는 코드에서 `fbx`를 직접 `Resources` 없이 참조하는 방식(§3 질문)으로 한다.

## 3. 확인이 필요한 점
1. **치수**: KayKit 칸은 2×2 단위(추정)라서 우리 1×1 칸에는 0.5배가 필요할 수 있다. 반입 후 실제 크기를 재서 `ArtManifest`의 스케일/오프셋에 넣는다.
2. **프리팹 참조 방식**: 코드가 fbx를 직접 가리키려면 씬이나 ScriptableObject의 직렬화 참조가 필요하고, `Resources.Load`는 규칙상 핫패스에서 못 쓴다. 후보: (a) `ArtCatalog` ScriptableObject 한 개에 ID → 프리팹 목록(Editor 스크립트로 생성), (b) `Resources/Art/<id>` 폴더 + 시작 때 한 번 캐시. (a)를 권장한다. 어느 쪽이든 ScriptableObject 에셋 생성은 Editor 스크립트로 한다.
3. **플레이어 애니메이션**: 이번 마일스톤은 정지 모델만 쓰고 애니메이션은 범위 밖으로 둘지(명세 §2는 범위 밖). 권장: 범위 밖.
4. **벽 표현**(`tile.wall`): 위 (a)/(b) 중 어느 쪽인지.
5. **빈칸**: `entity.switch`, `entity.item_bomb`, `entity.hook_point`는 맞는 모델이 없다. 플레이스홀더로 두고 `ASSET_REQUESTS.md`에 남긴다.

## 4. 반입 예상 규모
위 추천 기준 Dungeon 모델 약 12개 + 텍스처 1장(17KB) + 캐릭터 2개(Knight, Skeleton 계열) 정도이고 fbx는 각각 수십~수백 KB라 LFS 한도에 여유가 있다.

## 5. 팩 선택
이 프로젝트는 KayKit(CC0) 팩만 쓴다.

## 6. 스타일 규칙 (확정 2026-12-01)
- **원칙: 한 화면의 한 종류(지형/소품)는 한 팩만 쓴다.** 섞는 경계를 "지형 ↔ 캐릭터"처럼 질감이 달라도 덜 거슬리는 곳에 둔다.
- **던전(플레이/에디터)**: 바닥·벽·문·열쇠·블록·캐릭터·적 모두 KayKit 우선. 던전 팩은 돌 바닥/벽/문/상자/통이 한 세트라 분위기가 맞고 캐릭터와 같은 작가라 통일된다. 벽은 얇은 패널 문제가 있으므로 반입 후 `pillar`/`wall_half`가 칸 블록처럼 보이는지 먼저 시험하고, 안 되면 바닥 타일을 세로로 늘려 벽 블록으로 쓴다.
- **마을 씬**: KayKit(잔디, 건물, 소품). 마을은 지금 UI 위주다.
- **톤 맞추기**: 혼용 요소는 재질 색 보정(채도/명도)과 한 개의 조명/포스트 프로세싱 볼륨으로 맞춘다. 요소별 개별 보정이 아니라 `ArtManifest` 항목의 색 곱(tint)으로 한다.
- 이 규칙은 시험 씬 한 장으로 확인한 뒤 확정한다. 그림 확인은 사람 몫이다.

## 7. 시험 씬 결과 (2026-12-01, 사용자 스크린샷, 눈대중이며 정확한 치수는 측정 필요)
- 임포트 오류와 분홍색(셰이더 실패) 없음. 재질도 그대로 연결돼 보인다.
- **크기**: KayKit `floor_tile_small`은 칸의 약 2배 폭이다(스케일 0.5 필요). `pillar`와 `wall_half`는 칸 높이의 3배 안팎으로 매우 높고 폭이 좁아 **칸 블록 벽으로는 쓸 수 없다**. Knight는 칸보다 1.3~1.5배, Skeleton_Minion은 칸과 비슷한 높이.
- **결론**: 벽은 바닥 타일(`floor_tile_small`)을 세로로 늘려 쓰고, 바닥은 `floor_tile_small`을 0.5배로 쓴다. 캐릭터는 칸에 맞게 배율 조정이 필요하다([임시]).

## 8. ④단계 연결표 (2026-12-01, 구현은 `Assets/Editor/ArtCatalogBuilder.cs`의 `Table`) [임시]

측정 치수(월드 단위, 1칸 = 1)로 정한 값이다. 눈대중 조정은 표 값을 고치고 `DBV > Art > Build Catalog`를 다시 누른다.

| ID | 모델 | 스케일 | 오프셋 | 비고 |
|---|---|---|---|---|
| tile.wall | KayKit floor_tile_small(세로로 늘림) | 0.5 / 높이 6.667 | y +0.667 | 높이는 ArtManifest가 규칙(벽 높이)대로 늘이고 줄인다 |
| tile.floor | KayKit floor_tile_small | 0.5 | y -0.025 | 윗면이 y 0 |
| tile.pit | KayKit floor_tile_grate_open | 가로 0.25 · 세로 0.5 | y -0.325 | 윗면 -0.3 |
| entity.push_block | KayKit box_large | 0.6 | - | |
| entity.door_locked / door_switch | KayKit wall_gated / wall_archedwindow_gated | 0.25 | - | 판 모양, 회전 규칙은 아래 |
| entity.bomb_wall | KayKit wall_cracked | 0.25 | - | 판 모양 |
| entity.block_reset | KayKit pillar_decorated | 0.3 | - | |
| entity.key_small / key_boss | KayKit key / keyring | 0.6 | - | 원점이 가운데 |
| marker.goal | KayKit flag_blue | 3 | z +0.33 | 원점이 z로 치우침 |
| player | KayKit Knight | 0.35 | y +0.06 | |
| entity.enemy_basic / boss | KayKit Skeleton_Minion / Skeleton_Warrior | 0.35 / 0.45 | y +0.06 | |
| entity.item_bomb | KayKit barrel | 2 | - | 폭탄답지 않다(사용자 확인). 전용 모델 요청은 `ASSET_REQUESTS.md`에 유지 |

플레이스홀더로 남긴 것: entity.switch, entity.hook_point, marker.start, 방 이동 포털(link 계열), 에디터 커서/대기 표식(맞는 모델 없음 또는 데칼/이펙트 성격).

**판 모양 회전 규칙** [임시]: 문/폭탄 벽은 기본으로 x축으로 넓다. 좌우 칸이 모두 벽이면 0도, 위아래 칸이 모두 벽이면 90도, 그 밖에는 0도(`RoomLayout.PanelYaw`). 방 한가운데 놓인 문은 방향을 고를 수 없어, 엔티티 방향(`facing`) 기능을 별도 작업으로 만든다.
