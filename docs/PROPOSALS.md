# PROPOSALS — 사람이 결정할 제안 (미결정)

> 루프가 혼자 정하면 안 되는 선택과 문서/코드 어긋남을 적는다. 승인되면 `docs/decisions.md`로 옮긴다.

(P-M1-1~3, P-M2-1은 2026-11-18에, P-M3-1~2와 P-M4-1은 2026-11-19~20에, P-M5-1은 2026-11-21에, P-M5.1-1은 2026-11-23에, P-M4.1-1은 2026-11-24에, P-V-1(마을 건설 시간), P-V-2(동시 건설 2개, 방치 봇 소비 비율 INFO)는 2026-12-15에 승인되어 `decisions.md`로 옮겼다.)

## P-M6-1: 낭비 봇 소비 비율 재적용 조건 (ECONOMY.md §5)

- **어긋남**: `ECONOMY.md` §5 낭비 봇 항목은 "던전 확장(방 추가)이 싱크로 들어오면 소비 비율을 다시 적용한다"고 한다. 방 추가는 M5에서 들어왔지만 방은 최대 30개(`DungeonLimits.MaxRooms`)라 일회 비용이 Wood 1,500 / Stone 900 정도, 유지비는 시간당 Stone 60으로 마을 최대 레벨 생산량(시간당 Wood 2,883 / Stone 1,922)에 비해 싱크가 못 된다. 그대로 재적용하면 판정이 실패한다.
- **선택지**: (a) 낭비 봇 판정 창을 72시간으로 한정하고 그 안에서만 비율을 적용, (b) 방 비용을 누진으로 올림, (c) 던전 요소 업그레이드 등 새 싱크 추가.
- **필요한 것**: 사람이 방향을 정하고 `ECONOMY.md` §5를 고친다. `decisions.md` 2026-11-27 항목에서 보류 중.

## P-CL-1: 전투와 화면 루프가 혼자 정한 것 (2026-12-17, `docs/specs/combat-and-look.md`)

- **상호작용 게임패드 버튼을 X에서 Y(North)로 옮김**: 명세 §4.2가 공격에 게임패드 X를 주어서 겹쳤다. 키보드 F는 그대로다. 다른 배치를 원하면 `InputSystemPlayerInput` 한 곳만 바꾸면 된다.
- **`PlayBootstrap.Peaceful`(전투를 멈추고 칸 규칙만 따르는 시험 훅)**: `first_dungeon`은 보스 목표 던전이라 전투가 끼면 솔버 경로만 따라가서는 깰 수 없다. 칸 규칙 흐름만 보는 기존 PlayMode 시험(`PlayBootstrapTests`)이 이 훅을 쓴다. 실제 플레이와 에디터 테스트 플레이에서는 꺼져 있다. 대안: 시험용 던전을 적 없는 것으로 바꾸기.
- **`InternalsVisibleTo("DBV.Unity.PlayTests")` 추가**: 전투 화면 PlayMode 시험이 `CombatSession.DamageForTest`/`SetPlayerHpForTest`(internal)를 쓴다. 이 때문에 PlayMode 시험에도 Core의 internal(`PuzzleModel` 포함)이 보인다.
- **`CombatTuning`에서 명세 표에 없는 보조 값 [임시]**: 넉백 0.1초×틱당 0.1칸, 기본 적 쉼 0.6초, 경직 0.3초, 공격 시작 거리(기본 1칸, 보스 1.8칸), 타격 판정 0.1초, 보스 속도 1.5칸/초, 보스 쉼 0.8초, 앞 베기 범위(1.5칸×폭 1.2), 내려찍기 반지름 2칸, 사망 화면 1.5초, 플레이어 휘두름 옆 폭 1칸, 전투 난수 시드 고정(`PlayBootstrap.CombatSeed`). 휘두름 쿨다운 0.35초는 "휘두르기 시작부터"로 읽었다.
- **자유 이동 보조 값 [임시]**: 되돌아갈 때 여유값 0.1칸, 한 축 입력이 막히면 통로 가운데로 맞춰 주는 모서리 보정(명세에 없음, 한 칸 통로를 돌기 쉽게), 블록을 밀려면 옆 어긋남 0.2칸 이내.
- ~~적과 플레이어 몸은 서로 겹친다~~ → 사용자 지시(2026-12-17)로 해결: 겹치거나 뚫고 지나가지 않는다(접촉 피해는 여전히 없음).
- **적 쓰러짐**: 전투에서 쓰러진 적은 그 틱에 바로 사라진다. 쓰러짐 동작은 D 단계에서 붙인다.
- **필요한 것**: 사람이 위 값과 선택을 그대로 둘지 확인한다. 바꾸면 수치는 `PlayTuning`/`CombatTuning` 한 곳이다.

## P-CL-2: DBV.Unity에 URP 참조가 없음 (D 단계 FXAA·색 보정)

- **상태**: 2026-12-17 사용자가 (a) URP 참조 추가를 승인했다. `decisions.md` 이동은 대화 모드에서 한다(루프는 decisions.md를 쓰지 않는다).

- **상황**: 명세 §4.5는 카메라 FXAA와 색 보정을 코드로 설정하라고 하는데, `DBV.Unity.asmdef`에 `Unity.RenderPipelines.Universal.Runtime`/`Core.Runtime` 참조가 없고 §9가 asmdef 변경을 막는다.
- **선택지**: (a) asmdef에 URP 참조 두 개를 더한다(사람 승인 필요, 깔끔함). (b) 리플렉션으로 `UniversalAdditionalCameraData.antialiasing`과 런타임 `Volume`/`ColorAdjustments`를 설정하고, 타입을 못 찾으면 건너뛴다(asmdef 무변경, 다음 루프 기본 계획).
- **필요한 것**: (a)를 원하면 다음 루프 전에 승인한다. 승인이 없으면 루프는 (b)로 진행하고 보고한다.

## P-CL-3: 전투와 화면 재개 루프가 혼자 정한 것 (2026-12-17)

- **몸 충돌 방식**: 적과 플레이어를 원(반지름 플레이어 0.3, 기본 적 0.3, 보스 0.4칸)으로 보고, 겹친 상태에서 더 가까워지는 이동만 거부한다. 적끼리는 겹칠 수 있다. 접촉 피해는 없다.
- **동작 클립**: 대기 `Idle_A`, 걷기 `Walking_A`, 공격 `Melee_1H_Attack_Chop`(0.35초로 빠르게), 피격 `Hit_A`(0.3초), 쓰러짐 `Death_A`. 보스도 같은 클립이다. 쓰러진 적은 0.8초(`PlayBootstrap.EnemyFadeTicks`) 뒤 사라진다.
- **UI 스프라이트 연결**: 버튼 `button_rectangle_depth_flat`, 패널 `input_rectangle`, 체력 막대 `slide_horizontal_grey`(+`_section_wide`). 9-slice 테두리와 모서리 축소 배율(버튼 4, 패널 3)은 [임시]. 색은 기존 `UiTheme` 그대로 곱했다(회색 그림 × 색).
- **글자와 버튼 크기**: FontBody·FontStatus 16, FontSmall 14, 작은 버튼/탭/토글/대화창 버튼을 2~6px 키웠다.
- **필요한 것**: 사람 점검에서 보기와 조작감을 확인하고, 바꿀 값은 `UiTheme`/`CharacterAnimator`/`CombatTuning` 한 곳이다.
