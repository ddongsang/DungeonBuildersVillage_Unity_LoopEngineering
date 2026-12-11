# 마을 연출(수령 아이콘, 건물 눌러 수령, 결과 표시) — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-12-11
> 마을 경제 연결(`_archive/village-economy.md`) 뒤의 화면 보강이다. **Core 변경 없음**, 저장 형식 변경 없음. 건설 시간·진행 바·완료 아이콘은 이 명세 범위 밖이다(§2).

## 0. 루프 준비 점검
- [ ] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8) — Q1~Q3 답이 필요하다
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터가 정의돼 있다 (§6)

## 1. 목적
지금은 쌓인 생산이 오른쪽 패널 글자로만 보이고, 수령과 건설 결과는 왼쪽 아래 상태 줄에 떠서 눈에 안 띈다. 건물 위에 미수령 아이콘을 띄우고, 건물을 직접 눌러 수령하며, 동작 결과를 누른 자리 근처에 띄워 마을이 "살아 있는" 느낌을 준다.

## 2. 범위
- **포함**
  - 건물(벌목장, 채석장) 위 미수령 아이콘: 쌓인 양이 있을 때만 보인다.
  - 건물을 눌러 수령(월드 클릭). 기존 오른쪽 `수령` 버튼은 유지한다.
  - 수령/건설/업그레이드 결과를 누른 건물 근처에 떠올랐다 사라지는 글자로 표시. 수령 버튼과 오른쪽 패널 버튼으로 한 동작은 건물 위(수령은 자원별 건물, 건설/업그레이드는 그 건물)에 띄운다.
- **범위 밖**
  - 건설 시간, 진행 바, 완료 아이콘, 동시 건설 수 (`GDD.md`/`ECONOMY.md`에 `[임시]`로 먼저 정해야 한다. `ECONOMY.md`는 에이전트가 고칠 수 없다).
  - 건물별 개별 수령(Core는 마지막 정산 시각이 하나뿐이다. Q1).
  - 저장 형식(`schemaVersion`) 변경, 새 자원/건물, 새 3D 모델·이미지(아트는 사람 담당).
  - 사운드, 입자 효과.

## 3. 기준 문서
- `specs/_archive/village-economy.md` §4.5(마을 HUD), §4.1(`PendingProduction`)
- `specs/_archive/village-terrain.md` §4.1(월드 이름표, 고정 원근 카메라)
- `CLAUDE.md` 아키텍처 규칙 2(Unity 쪽은 규칙을 갖지 않는다), 5(시각 자원은 `ArtManifest` ID), Unity C# pitfalls

## 4. 규칙과 모델

### 4.1 건물별 미수령 (Core 변경 없이)
- 건물의 출력 자원은 `VillageModel.Output(type)`이다(벌목장→Wood, 채석장→Stone). 건물별 미수령 = `VillageGame.Pending()`의 해당 자원 값이다. 새 Core API를 만들지 않는다.
- 건물 위 아이콘은 그 값이 **1 이상이고 건물이 지어졌을 때(레벨 ≥ 1)** 보인다.
- 이 값은 화면 표시용 보조 계산이고 규칙이 아니다. 판정은 `RefreshEconomy`가 이미 부르는 `_game.Pending()` 결과를 재사용한다(프레임당 한 번).

### 4.2 월드 아이콘 (`VillageView`)
- `SetPending(BuildingType type, long amount)`: 건물 이름표 위쪽에 아이콘과 양(`+12`)을 보이거나 숨긴다. 같은 값이면 아무것도 하지 않는다.
- 아이콘은 `ArtManifest` ID `village.pending.wood`/`village.pending.stone`으로 만든다. **그림 자원이 아직 없으므로 지금은 색 있는 작은 큐브/구 placeholder + 글자**로 만들고 `ASSET_REQUESTS.md`에 항목을 추가한다(`blocked: art`는 이 항목만). ID는 `ArtManifest`에 상수로 추가하고, 카탈로그에 없으면 placeholder를 만든다(기존 `village.plot` 처리 방식을 따른다).
- 높이는 건물 이름표(`LabelHeight` 5)와 겹치지 않게 그 위 [임시] `PendingIconHeight`. 글자는 기존 `WorldLabels.Make`를 쓴다. 카메라 피치와 같은 회전, 같은 방식의 스케일.
- 가벼운 위아래 흔들림(사인, `Time.unscaledTime`)으로 눈에 띄게 한다. 진폭/속도는 [임시]. 프레임마다 할당하지 않는다.
- 언어를 바꿔도(`ApplyLanguage`) 글꼴이 맞게 바뀐다.

### 4.3 건물 눌러 수령 (월드 클릭)
- `VillageBootstrap`이 마우스/터치 눌림을 읽는다(`UnityEngine.InputSystem`, 이미 `Keyboard`를 쓰고 있음). 눌린 화면 좌표를 카메라 레이로 바꿔 건물 영역에 맞았는지 본다.
- **판정은 물리 콜라이더 없이** 한다: 건물마다 월드 좌표 중심과 반경(XZ 평면, [임시] `PickRadius`)을 두고, 레이와 지면 높이 평면의 교점이 반경 안인지 본다(`VillageView.PickBuilding(Ray)`가 `BuildingType?`을 돌려줌). 콜라이더를 붙이면 프리팹 편집과 충돌한다.
- UI(캔버스) 위를 눌렀으면 월드 클릭으로 치지 않는다(`EventSystem.IsPointerOverGameObject`). 다이얼로그/팝업이 열려 있으면(`DialogOpen`) 무시한다.
- 건물을 누르면 기존 `Collect()`를 부른다(전체 수령, Q1). 받은 게 없으면 아무 일도 없다(떠오르는 글자 없음).
- 레벨 0(미건설) 빈 터를 누르면 그 건물의 건설을 시도한다(`LevelUp(type)`, 오른쪽 패널의 `건설` 버튼과 같은 경로). 살 수 없으면 아무 일도 없다. 레벨 1 이상 건물은 수령만 하고 업그레이드는 하지 않는다(실수 지출 방지).

### 4.4 떠오르는 결과 글자
- `VillageFloaters`(새 클래스, Unity 쪽): 월드 좌표에서 글자를 만들어 위로 올라가며 서서히 사라지고 `Destroy`된다. 수명 [임시] `FloatSeconds` = 1.5, 상승 높이 [임시] `FloatRise` = 2.5. 동시에 최대 [임시] 8개(넘으면 가장 오래된 것을 지움).
- 풀링은 하지 않는다(빈도가 낮다). 대신 `Update`에서 한 번에 하나의 리스트만 순회한다.
- 표시 문구(모두 `UiText` 키, `UiTextEn.cs`와 `UiTextKo.cs`에 같이 추가):
  - 수령: 건물 위에 `+{0}`(자원 이름 색은 `UiTheme`에서). 벌목장 쪽 목재, 채석장 쪽 석재로 나눠 각 건물 위에 띄운다.
  - 건설/업그레이드 성공: 그 건물 위에 `village.built`/`village.upgraded` 기존 문구를 재사용.
  - 저장 실패: 마을 중앙 위에 `village.save.failed`(기존 문구, 오래 보이게 [임시] 2배 수명).
- 기존 왼쪽 아래 상태 줄과 `BannerText`는 **그대로 둔다**(시험 기대값 보존). 떠오르는 글자는 추가 표시다.
- 색과 글자 크기는 `UiTheme`에서 가져온다(`new Color(` 직접 사용 금지, `UiThemeTests`).

### 4.5 시험 훅
- `VillageView`: `PendingIconShown(BuildingType)`, `PendingIconText(BuildingType)`, `PickBuilding(Ray)`.
- `VillageBootstrap`: `ClickWorld(Vector2 screenPos)`(월드 클릭 경로를 시험에서 직접 부름), `FloaterCount`.
- PlayTests는 UnityEngine.UI를 참조하지 않는다. 화면 문구는 위 훅으로 확인한다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 변화 없음 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 870개 이상(기존과 같거나 많음) |
| 2 | Core 순수성, Village→Dungeon 참조 없음 | 순수성 점검(명세 패턴) | 0건 |
| 3 | EditMode 시험 통과(`UiTextTests` 키 집합 일치 포함) | `powershell -File scripts/test-unity.ps1` | 실패 0, 기존 1093개 이상 |
| 4 | PlayMode 시험 통과(새 시험 포함) | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 실패 0, 결과 파일 수정 시각이 방금, `total` 134보다 큼 |
| 5 | 새 Unity 코드에 `CreatePrimitive`/`Instantiate`/`Resources.Load` 없음(`ArtManifest.cs` 밖) | 기존 점검 시험 | 통과 |
| 6 | 화면 문구 리터럴 없음, 직접 색 없음 | `UiLiteralTests`, `UiThemeTests` | 통과 |

## 6. 검증 데이터 (PlayMode 시험 목록)
`MemoryVillageStore`에 `VillageSave.Write`로 상태를 넣어 `VillageBootstrap`을 띄운다(씬 없이 `AddComponent`).
1. 레벨 1 벌목장 + 시계를 1시간 앞으로 → `PendingIconShown(LumberYard)` true, 텍스트가 `+{벌목장 1시간 생산}`. 채석장 레벨 0이면 아이콘 false.
2. 미수령이 0이면 두 아이콘 모두 false. 수령 뒤 즉시 false.
3. 레벨 0 건물은 쌓인 생산이 있어도 아이콘 false.
4. `ClickWorld`를 벌목장의 화면 좌표에 → 수령되고 잔액 증가, 미수령 0, `FloaterCount` 1 이상. 허공 좌표 → 아무 변화 없음.
5. 빈 터(레벨 0) 좌표 클릭 → 목재가 충분하면 레벨 1이 되고 비용이 차감된다. 부족하면 변화 없음. 레벨 1 건물 클릭은 업그레이드하지 않는다.
6. `DialogOpen`일 때 클릭 무시.
7. `Collect` 버튼 경로와 건물 클릭 경로의 결과 잔액이 같다.
8. 건설 성공 시 그 건물 위 떠오르는 글자가 생기고 `FloatSeconds` 뒤 사라진다(시간을 흘린 뒤 `FloaterCount` 0).
9. 떠오르는 글자 9개째에서 가장 오래된 것이 지워져 8개를 넘지 않는다.
10. 언어 전환(`UiText.Current`, `try/finally`로 복원) 뒤 아이콘 글꼴이 유지되고 문구가 깨지지 않는다.
11. 기존 시험(상태 줄 문구, `BannerText`)의 기대값은 바뀌지 않는다.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| `PendingIconHeight` | 이름표 위 약 2 | `VillageView` 상수 |
| 아이콘 흔들림 진폭/속도 | 0.3 / 2Hz | `VillageView` 상수 |
| `PickRadius` | 3 | `VillageView` 상수 |
| `FloatSeconds`, `FloatRise`, 최대 개수 | 1.5, 2.5, 8 | `VillageFloaters` 상수 |
| 아이콘 placeholder 모양과 색 | 작은 구, 목재 갈색/석재 회색 | `ArtManifest` + `UiTheme` |

## 8. Open Questions
> 루프는 여기를 임의로 정하지 않는다. 답이 오면 §4에 반영하고 지운다.
- 결정됨(2026-12-10): Q1 = 전체 수령(A). Q2 = 빈 터 클릭은 건설 시도(B, §4.3).
- 결정됨(2026-12-11): Q3 = 지금은 placeholder. UI 팩 `Free_Medieval_Fantasy_UI_Pack`은 재배포 금지 조항 때문에 보류, `progress.md` Blocked와 `ASSET_REQUESTS.md`에서 추적.

## 9. 제약
- Core 변경 없음(`UnityEngine` 참조 없음, 새 규칙 없음). 규칙은 Core가 갖고 이 명세는 표시와 입력만 다룬다.
- 새 패키지·다운로드 없음. 아트는 만들지 않는다(placeholder + `ASSET_REQUESTS.md`).
- Unity 코드에서 `Update`/핫패스에 `Find*`/`GetComponent`/`Resources.Load` 금지, 이벤트는 `OnEnable`/`OnDisable` 쌍, `UnityEngine.Object` null 비교는 `!= null`.
- Unity 파일에 `DungeonSolver|PuzzleModel|DungeonValidator|DungeonCosts|TryDebit|.Credit(` 문자열을 주석에도 쓰지 않는다(Village↔Dungeon 점검 패턴).
- 기존 시험 기대값을 바꾸지 않는다.
- 대화 모드: 구현은 단계마다(① 아이콘 ② 월드 클릭 수령 ③ 떠오르는 글자) 멈춰서 사용자 확인을 받는다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: ① `1755d90`, ② `ed847e7`, ③ `36a1d6f`. 사람 점검 ①②③ 모두 이상 없음(2026-12-11).
- 진행 순서(대화 모드, 단계마다 확인): ① 건물 위 미수령 아이콘 → ② 월드 클릭 수령 → ③ 떠오르는 결과 글자.
