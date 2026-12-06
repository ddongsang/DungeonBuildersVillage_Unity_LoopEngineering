# 마을 3D 화면 — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-12-03
> 대화 모드로 구현한다(단계마다 멈추고 사람이 확인).

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5, 사람 점검 1건은 별도)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

## 1. 목적
지금 버튼만 있는 마을 씬에 지면, 벌목장, 채석장, 꾸밈을 3D로 보여 준다. 경제 연결은 다음 명세에서 한다.

## 2. 범위
- **포함**: 마을 3D 뷰(육각 지면, 건물 2종, 나무·바위·자원 더미 꾸밈), 건물 이름표(한/영), 마을 고정 쿼터뷰 직교 카메라, `ArtManifest` ID와 플레이스홀더, KayKit Medieval Hexagon 모델 반입과 `ArtCatalogBuilder` 표 추가.
- **범위 밖**: `VillageModel`/원장 연결, 건설·업그레이드·수령 UI, 레벨별 외형, 마을 저장, 에디터 샌드박스 원장 교체, 건물 클릭/선택, 카메라 이동·줌, 애니메이션, 주민, 사운드, 던전 화면의 아트 변경, 새 패키지, asmdef/`Packages`/`ProjectSettings` 수정, 씬/프리팹 YAML 편집.

## 3. 기준 문서와 결정
- `design/GDD.md` §4(쿼터뷰 직교), §6(건물 2~3종), §7(대규모 마을은 비목표)
- `specs/_archive/m6-2-share-ui.md` §4.3, §4.6(마을 씬의 버튼과 팝업은 그대로 둔다)
- `specs/_archive/m6-3-ui-art.md` §4.4(`ArtCatalog`)
- **결정**: 마을은 **KayKit Medieval Hexagon**을 쓴다(던전 팩에는 건물 모델이 없다). "한 화면의 지형·소품은 한 팩만"은 유지하므로 마을의 지면과 꾸밈도 이 팩에서 가져온다. (`decisions.md` 2026-12-03.)

## 4. 규칙과 모델
### 4.1 구성
- `VillageLayout`(`Assets/Scripts/Unity/Village/`, 순수 데이터): 배치 목록 `(artId, 육각 좌표 q/r, 칸 안 오프셋, yaw)`. 좌표 → 월드 좌표 변환 함수와 타일 치수 상수도 여기 둔다.
- `VillageView`(같은 폴더): `VillageLayout`을 `ArtManifest.Create`로 만들고 이름표를 붙인다. 규칙과 상태는 없다.
- `VillageBootstrap`: `Initialize`에서 `VillageView`를 만들고 카메라를 설정한다. `BuildWorld` 필드(기본 true)로 끌 수 있다. 다시 `Initialize`해도 오브젝트가 중복되지 않는다.
- 카메라: `Camera.main`(없으면 지금처럼 생성)을 직교, 고정 각도로 맞추고 배경을 `UiTheme.CameraBackground` 단색으로 둔다. 씬 파일은 고치지 않는다. 씬의 Directional Light를 그대로 쓰고, 씬에 조명이 하나도 없을 때만 만든다.

### 4.2 배치 [임시]
- 지면: 중심에서 반지름 2의 육각 19칸.
- 벌목장과 채석장은 중앙을 사이에 두고 좌우에 1개씩, 각각 옆에 자원 더미(목재/석재).
- 벌목장 쪽에 나무, 채석장 쪽에 바위, 중앙에 집 1채.
- 나무는 묶음 모델이라 한 칸에 하나씩 3칸에 둔다. 건물 3종은 문이 카메라를 보게 돌리고, 자원 더미는 건물과 겹치지 않게 놓는다.
- 두 건물은 레벨과 무관하게 항상 지어진 모습으로 보인다(`VillageModel`은 레벨 0이 미건설이지만 이번에는 연결하지 않는다).
- 왼쪽 위 버튼에 건물이 가려지지 않아야 한다(사람 점검).

### 4.3 ArtManifest ID와 모델 후보
| ID | 모델(KayKit Medieval Hexagon) | 플레이스홀더 |
|---|---|---|
| `village.ground` | `hex_grass` | 납작한 원기둥, 초록 |
| `village.lumber_yard` | `building_lumbermill_blue` | 상자, 갈색 |
| `village.quarry` | `building_mine_blue` | 상자, 회색 |
| `village.home` | `building_home_A_blue` | 상자, 크림색 |
| `village.tree` | `trees_A_small` | 캡슐, 진초록 |
| `village.rock` | `rock_single_A` | 구, 회색 |
| `village.stock_wood` | `resource_lumber` | 작은 상자, 갈색 |
| `village.stock_stone` | `resource_stone` | 작은 상자, 회색 |

### 4.4 이름표
`village.building.lumber_yard`(Lumber Yard / 벌목장), `village.building.quarry`(Quarry / 채석장). `UiTextEn`/`UiTextKo`에 추가하고, 언어 전환 버튼을 누르면 바로 바뀐다.

### 4.5 아트 반입
- 원본: `D:\Download\KayKit_Medieval_Hexagon_Pack_1.0_FREE.zip` (사람이 내려받은 것, `License.txt` = CC0 확인).
- 위 표의 FBX와 `hexagons_medieval.png`, `License.txt`만 `Assets/Art/KayKit/Village/`에 복사한다. `.meta`는 Unity가 만든다.
- `ASSET_LICENSES.md`에 행을 추가한다.
- fbx/png는 LFS 대상이다. 커밋 뒤 `git lfs ls-files`로 확인한다.

### 4.6 단계
1. 코드와 플레이스홀더(ID, 배치, 뷰, 카메라, 이름표, 시험). → 화면 확인
2. 모델 반입, 치수 측정, `ArtCatalogBuilder` 표 추가, `DBV > Art > Build Catalog`. → 화면 확인
3. 배치·카메라 값 조정과 문서 마무리.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 유지 | `powershell -File scripts/test-core.ps1` | 실패 0, 837개 이상 |
| 2 | EditMode 통과(§6 불변식 1~4 포함) | `powershell -File scripts/test-unity.ps1` | 종료 코드 0, 실패 0 |
| 3 | PlayMode 통과(§6 불변식 5~7 포함), 기존 `VillageUiTests` 기대값 변경 없음 | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0, 실패 0, total > 0 |
| 4 | Core 변경 없음 | `git diff --stat 06ca675 -- Assets/Scripts/Core` | 출력 없음 |
| 5 | 모델이 LFS로 들어감 | `git lfs ls-files -I "Assets/Art/KayKit/Village/**"` | §4.5의 fbx/png 전부 |

사람 점검: 마을 씬에서 지면·건물·꾸밈이 보이고, 모델이 겹치거나 뜨지 않으며, 버튼과 팝업이 정상이고, 한/영 전환 때 이름표가 바뀐다.

## 6. 검증 데이터 (불변식)
1. `VillageLayout`의 모든 artId가 `ArtManifest.AllIds`에 있다.
2. 지면은 19칸이고 좌표가 중복되지 않는다.
3. 벌목장과 채석장은 정확히 1개씩이고 서로 다른 지면 칸 위에 있다. 지면 밖 배치는 없다.
4. 새 UI 문구 키가 영문/한글 표에 모두 있다(기존 `UiText` 시험).
5. 카탈로그가 비어 있어도 뷰가 배치 수만큼 오브젝트를 만든다.
6. `Initialize`를 두 번 불러도 오브젝트 수가 같다.
7. 초기화 뒤 마을 카메라(`VillageBootstrap.WorldCamera`)는 직교다.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 지면 반지름 | 2 | `VillageLayout` |
| 건물/꾸밈 배치 | §4.2 | `VillageLayout` |
| 타일 치수, 모델 배율·원점 | 폭 2.0, 원점은 바닥, 배율 1(바위만 2.5) | `VillageLayout`, `ArtCatalogBuilder.Table` |
| 건물 색 | blue | `ArtCatalogBuilder.Table` |
| 건물 회전 | 240도 | `VillageLayout.Front` |
| 이름표 높이 | 2.3 | `VillageView` |
| 카메라 각도·크기 | 피치 45도, 요 45도, 직교 크기는 지면이 다 보이는 값 | `VillageView` |
| 건물은 항상 지어진 모습 | 예 | `VillageLayout` |

## 8. Open Questions
없음. §4.2 배치와 §4.3 모델 후보는 2026-12-03에 승인됐다.

## 9. 제약
Core 수정 없음. 시각 오브젝트는 `ArtManifest.Create`로만 만든다. 색과 글자 크기는 `UiTheme`(월드 색은 `ArtManifest`/`WorldLabels`). 화면 문구는 `UiText` 키. 새 패키지 금지.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `e72a297` (2026-12-03). 완료 조건 1~5와 사람 점검 통과.
- 대화 모드 전용이라 `/goal` 프롬프트는 두지 않는다.
