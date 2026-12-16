# ASSET_REQUESTS — 에이전트가 사람에게 요청하는 아트 목록

에이전트는 아트를 직접 만들거나 받지 않는다. 필요한 항목을 아래에 추가하고 플레이스홀더로 진행한다.

## 사용 방법 (에이전트)
항목마다 한 줄씩 추가:
`| ID | 용도 | 형식/크기 | 스타일 | 우선순위 | 상태 |`

우선순위: P0(진행 막힘) / P1(다음 마일스톤 전) / P2(나중)
상태: `requested` → `provided`(사람이 넣음) → `integrated`(ArtManifest 연결 완료)

## 요청 목록
| ID | 용도 | 형식/크기 | 스타일 | 우선순위 | 상태 |
|---|---|---|---|---|---|
| (예) tile.floor.stone | 던전 바닥 | 3D 모듈 1×1 칸, 프리팹 또는 FBX | 로우폴리 | P1 | requested |
| tile.floor | 던전 바닥 칸 | 3D 모듈 1×1, 프리팹 또는 FBX | 로우폴리 | P2 | integrated (M6.3 ④: KayKit floor_tile_small) / 대체 전 (M4 플레이스홀더: 단색 납작 큐브) |
| tile.wall | 던전 벽 칸(가까운 변은 낮은 벽 변형 필요) | 3D 모듈 1×1×1 + 낮은 변형 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit floor_tile_small(세로로 늘림)) / 대체 전 (M4 플레이스홀더: 단색 큐브) |
| tile.pit | 구덩이 칸 | 3D 모듈 1×1 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit floor_tile_grate_open) / 대체 전 (M4 플레이스홀더: 어두운 낮은 큐브) |
| marker.start | 시작 칸 표식 | 바닥 데칼 또는 작은 모델 | 단순 | P2 | requested (M4 플레이스홀더: 파란 원판) |
| marker.goal | 목표 칸 표식 | 바닥 데칼 또는 작은 모델 | 단순 | P2 | integrated (M6.3 ④: KayKit flag_blue) / 대체 전 (M4 플레이스홀더: 노란 원판) |
| player | 플레이어 캐릭터 | 3D 모델 1칸 크기, 4방향 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit Knight) / 대체 전 (M4 플레이스홀더: 파란 캡슐) |
| entity.key_small | 소형 열쇠 | 3D 모델 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit key) / 대체 전 (M4 플레이스홀더: 노란 구) |
| entity.key_boss | 보스 열쇠 | 3D 모델 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit keyring) / 대체 전 (M4 플레이스홀더: 빨간 구) |
| entity.door_locked | 잠긴 문(다른 문/블록과 한눈에 구분되어야 함) | 3D 모델 1칸 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit wall_gated) / 대체 전 (M4.1 플레이스홀더: 짙은 빨강의 얇고 높은 직육면체) |
| entity.switch | 스위치(눌림 상태 변형 필요) | 3D 모델 | 로우폴리 | P2 | requested (M4 플레이스홀더: 초록 원판) |
| entity.door_switch | 스위치로 열리는 문 | 3D 모델 1칸 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit wall_archedwindow_gated) / 대체 전 (M4.1 플레이스홀더: 청록의 얇고 높은 직육면체, 번호 라벨 D1) |
| entity.push_block | 미는 블록 | 3D 모델 1칸 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit box_large) / 대체 전 (M4.1 플레이스홀더: 밝은 돌 회색 큐브) |
| entity.bomb_wall | 폭탄으로 부서지는 벽(균열 표현) | 3D 모델 1칸 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit wall_cracked) / 대체 전 (M4.1 플레이스홀더: 갈색 기운의 낮은 큐브) |
| entity.block_reset | 밀기 블록 리셋 기둥(접촉하면 F 안내가 뜸) | 3D 모델 1칸, 높이 약 1.2 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit pillar_decorated) / 대체 전 (M4.1 플레이스홀더: 밝은 주황 원기둥) |
| marker.link / marker.link_oneway (+ beam) | 방 이동 포털(링 + 기둥, 양방향/편도 색 구분) | 바닥 링 데칼 + 빛 기둥 이펙트 | 단순 | P2 | requested (M4.1 플레이스홀더: 큰 원판 + 얇은 원기둥, 보라/주황) |
| entity.item_bomb | 폭탄 아이템 | 3D 모델 | 로우폴리 | P2 | requested (M6.3 ④: 임시로 KayKit barrel 연결, 폭탄답지 않아 전용 모델 필요) / 대체 전 (M4 플레이스홀더: 검은 구) |
| entity.hook_point | 갈고리 지점(후속 기믹) | 3D 모델 | 로우폴리 | P2 | requested (M4 플레이스홀더: 회색 원기둥) |
| entity.enemy_basic | 기본 적 | 3D 모델 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit Skeleton_Minion) / 대체 전 (M4 플레이스홀더: 붉은 캡슐) |
| entity.boss | 보스 | 3D 모델 | 로우폴리 | P2 | integrated (M6.3 ④: KayKit Skeleton_Warrior) / 대체 전 (M4 플레이스홀더: 보라 캡슐) |
| marker.link | 방 연결(양방향) 끝점 표식(에디터) | 바닥 데칼 또는 작은 모델 | 단순 | P2 | requested (M5 플레이스홀더: 보라 원판) |
| marker.link_oneway | 일방 연결(낙하 등) 끝점 표식(에디터) | 바닥 데칼 또는 작은 모델 | 단순 | P2 | requested (M5 플레이스홀더: 주황 원판) |
| marker.cursor | 에디터 커서(포인터가 가리키는 칸) | 바닥 데칼 | 단순 | P2 | requested (M5 플레이스홀더: 흰 원판) |
| marker.pending | 에디터 2단계 클릭 도구의 대기 표식 | 바닥 데칼 | 단순 | P2 | requested (M5 플레이스홀더: 분홍 원판) |
| marker.selection | 에디터에서 선택한 엔티티 칸 표식 | 바닥 데칼 또는 테두리 | 단순 | P3 | requested (엔티티 방향 기능 플레이스홀더: 노란 원판) |
| village.pending.wood / village.pending.stone | 마을 건물 위 미수령 아이콘(목재/석재, 약 64px 이하 또는 작은 3D 모델) | 투명 PNG 또는 작은 모델 | 로우폴리 3D 마을과 어울리는 단순한 것 | P2 | requested (village-feedback ①: 갈색/회색 구 placeholder). 후보였던 Free Medieval Fantasy UI Pack은 "파일 그대로 재배포 금지"라 공개 저장소 커밋 방식이 정해질 때까지 보류 |
| village.ready | 마을 건물 위 건설 완료 대기 아이콘(눌러서 적용) | 투명 PNG 또는 작은 모델 | 미수령 아이콘과 구분되는 단순한 것 | P2 | requested (village-build-time 3-②: 초록 구 placeholder) |
| village.build_bar.back / village.build_bar.fill | 건설 진행 막대의 바탕과 채움 | 가로 막대 모델 또는 텍스처 | 단순, 바탕과 채움이 잘 구분됨 | P3 | requested (village-build-time 3-②: 어두운 막대 + 초록 막대 placeholder) |
| font.ui | 에디터 UI 한글 폰트(지금은 영문 라벨, 내장 LegacyRuntime 폰트 사용) | TTF/OTF | 가독성 우선 | P2 | integrated (M6.3: Barlow Condensed / Noto Sans KR, `UiFonts`) |
