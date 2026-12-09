# 반투명 커서 미리보기(디더) — 구현 명세

> 상태: 구현됨(①②단계 완료, 사람 점검 완료) · 마지막 업데이트: 2026-12-07
> 대화 모드 작업이다. 사용자가 이 문서를 읽고 GO를 줘야 시작한다. 순서: ① 셰이더 가져오기(에이전트 복사) + 그래프 수정(사용자, §4.2 빌드 시트) → ② 코드(재질 생성 메뉴, 카탈로그, 미리보기 재질 교체, 시험) → 사람 점검. 단계마다 사용자 확인.
> 출처: `docs/specs/_archive/entity-placement.md` §2 범위 밖, §4.7의 알려진 한계("반투명이 아니라서 놓인 것과 구별하기 어렵다"). 방법은 2026-12-07 대화에서 FantasyManager_Unity의 `SG_DitherFade`를 가져와 Shader Graph 창에서 `_BaseColor`를 더하는 방식(가)으로 정했다. 손으로 쓴 HLSL(나)은 기각.

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5, 사람 점검 제외)
- [x] (c) 검증 데이터가 정의돼 있다 (§6)
- 대화 모드 작업이다. ① 단계에 사용자의 Editor 작업이 있어 루프에 넘기지 않는다.

## 1. 목적
에디터의 커서 미리보기를 점 무늬 반투명(디더)으로 그려, 이미 놓인 엔티티와 한눈에 구별되게 한다. 놓을 수 없는 칸의 빨간 틴트는 그대로 유지한다.

## 2. 범위
- **포함**: `SG_DitherFade` 셰이더를 DBV로 가져오기, `_BaseColor` 속성 추가(사용자), 아틀라스별 디더 재질 생성 메뉴, `ArtCatalog`에 디더 재질 목록, `EditGridView.SetPreview`의 재질 교체, 미리보기 그림자 끄기, 시험.
- **범위 밖**: 미리보기 이외의 반투명(가림 페이드, 방 비활성 표시, 마을 건물 등), 서서히 나타나고 사라지는 연출, 진짜 투명(Transparent) 재질, 플레이 화면, 바닥/벽 등 엔티티 이외 도구의 미리보기(지금 없음, 새로 만들지 않는다), 셰이더 그래프의 다른 수정.

## 3. 기준 문서
- `docs/specs/_archive/entity-placement.md` §4.7(미리보기 구조, 빨간 틴트), §9(재질 에셋은 수정하지 않는다)
- FantasyManager_Unity `docs/decisions.md` 2026-12-01 "가림 반투명 = 디더 Shader Graph, 가릴 때만 머티리얼 교체"(투명 대신 디더를 쓴 이유: 깊이, 겹친 메시, 그림자)
- `CLAUDE.md` 아키텍처 규칙 5(`ArtManifest` ID), Git/Unity 파일 규칙(`.meta`, YAML 직접 편집 금지)

## 4. 규칙과 모델

### 4.1 셰이더 가져오기 (에이전트)
- `C:\Project\FantasyManager_Unity\Assets\_Project\Art\Shaders\SG_DitherFade.shadergraph`를 `Assets/Art/Shaders/SG_DitherFade.shadergraph`로 **파일만** 복사한다. `.meta`는 복사하지 않는다(Unity가 새 GUID로 만든다. FM과 GUID가 겹치지 않게).
- 두 프로젝트는 Unity 6000.3.23f1, URP 17.3.0으로 같다(확인함). 셰이더 이름은 그래프 경로 기준 `Shader Graphs/SG_DitherFade`.
- 셰이더는 사용자가 FM에서 직접 만든 것이라 외부 에셋이 아니다. `ASSET_LICENSES.md`에 적지 않는다.
- 지금 구성(변경 없음): URP Lit, Opaque, Alpha Clip, 양면, 속성 `_BaseMap`(Texture2D, 기본 흰색), `_Fade`(Float). `Dither` 노드로 픽셀을 버려 반투명처럼 보인다.

### 4.2 `_BaseColor` 추가 (사용자, Shader Graph 창, 약 3분)
1. `Assets/Art/Shaders/SG_DitherFade.shadergraph`를 더블클릭해 연다.
2. Blackboard의 `+` → **Color**. 이름 `Base Color`, Graph Inspector에서 **Reference = `_BaseColor`**, Default = 흰색 (1, 1, 1, 1), Mode = Default.
3. `Base Color`를 그래프로 끌어 놓고 **Multiply** 노드를 하나 만든다.
4. `Sample Texture 2D`의 **RGBA** 출력 → Multiply **A**, `Base Color` → Multiply **B**.
5. Multiply **Out** → Fragment의 **Base Color** 입력(기존 `Sample Texture 2D` → Base Color 연결을 대신한다).
6. Alpha / Alpha Clip Threshold 쪽 연결은 건드리지 않는다. **Save Asset**.
- 완료 확인: 에이전트가 그래프 파일에서 `"m_DefaultReferenceName": "_BaseColor"`와 Multiply 노드를 찾는다(§5 조건 1).

### 4.3 디더 재질 (에이전트, Editor 메뉴)
- 메뉴 `DBV/Art/Build Preview Materials`(새 Editor 스크립트, `ArtCatalogBuilder`와 같은 방식). 재질 YAML을 텍스트로 쓰지 않는다.
- 만드는 재질(`Assets/Art/Materials/Preview/`):

| 재질 | `_BaseMap` | 쓰는 엔티티 |
|---|---|---|
| `M_Preview_Dungeon` | `KayKit/Dungeon/dungeon_texture.png` | 블록, 문 2종, 폭탄 벽, 리셋 기둥, 열쇠 2종 |
| `M_Preview_Skeleton` | `KayKit/Characters/Skeletons/skeleton_texture.png` | 적, 보스 |
| `M_Preview_Hexagon` | `KayKit/Village/hexagons_medieval.png` | 폭탄 아이템(barrel) |
| `M_Preview_Plain` | 없음(흰색) | 플레이스홀더(스위치, 갈고리 지점 등) |

- 모든 재질: `_BaseColor` 흰색, `_Fade` = `PreviewFade` [임시] 0.6(§7).
- 메뉴는 재질을 만든 뒤 `ArtCatalog.asset`의 디더 재질 목록을 채운다(§4.4). 다시 실행하면 같은 경로의 재질을 덮어쓴다.
- 표에 없는 아틀라스를 쓰는 엔티티가 생기면 시험(§6 E2)이 막는다. 그때 표에 행을 더한다.

### 4.4 카탈로그
- `ArtCatalog`에 `[SerializeField] private List<Material> _previewMaterials`와 조회 함수 `TryGetPreviewMaterial(Texture baseMap, out Material m)`를 더한다. 대응은 **재질의 `_BaseMap` 텍스처가 같은 것**으로 찾는다(엔티티별 표를 따로 두지 않는다). `baseMap == null`이면 `M_Preview_Plain`.
- 카탈로그가 Resources에 있고 재질을 참조하므로 빌드에 셰이더가 함께 들어간다(별도의 Always Included 설정 불필요).

### 4.5 미리보기 재질 교체 (`EditGridView.SetPreview`)
- 미리보기 오브젝트를 새로 만들 때만(지금처럼 type/방향/틴트가 바뀔 때) 다음 순서로 처리한다. 위치만 옮길 때는 하지 않는다.
  1. `ArtManifest.Create`로 만든다(지금과 같음).
  2. 모든 자식 렌더러의 재질 칸을 디더 재질로 바꾼다(`sharedMaterials` 배열 교체, 원래 재질 에셋은 수정하지 않음). 칸마다 원래 재질의 `_BaseMap`으로 대응을 찾고, 못 찾으면 그 칸은 원래 재질 그대로 두고 경고를 한 번 남긴다.
  3. 렌더러의 `shadowCastingMode = Off`(점 무늬 그림자가 바닥에 생기지 않게).
  4. 놓을 수 없는 칸이면 `ArtManifest.MultiplyColor`로 빨간 틴트(지금과 같음). 디더 재질의 `_BaseColor`가 흰색이라 결과는 빨강이다. 플레이스홀더는 속성 블록 색이 이미 있어 그 색에 곱해진다.
- 교체 코드는 `ArtManifest`에 `ApplyPreviewLook(GameObject)` 한 곳으로 둔다(시각 처리 위치를 한 곳에 모으는 기존 구조). 카탈로그가 없거나 디더 재질이 비어 있으면 아무것도 하지 않는다(지금의 불투명 미리보기로 돌아감).
- 놓인 엔티티, 플레이 화면, 마을은 건드리지 않는다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | 그래프에 `_BaseColor`와 곱하기 노드가 있다 | `Select-String -Path Assets/Art/Shaders/SG_DitherFade.shadergraph -Pattern '"_BaseColor"','MultiplyNode'` | 두 패턴 모두 1건 이상 |
| 2 | Core 시험 통과, Core 변경 없음 | `powershell -File scripts/test-core.ps1`, `git diff --stat -- Assets/Scripts/Core` | 실패 0 / 출력 없음 |
| 3 | EditMode 시험 통과(§6 E1~E3 포함) | `powershell -File scripts/test-unity.ps1` | `Exiting with code 0`, 실패 0 |
| 4 | PlayMode 시험 통과(§6 P1~P3 포함, 기존 미리보기 시험 유지) | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | `Exiting with code 0`, 실패 0, 결과 파일 수정 시각이 방금 |
| 5 | 사람 점검(에디터): (a) 미리보기가 점 무늬 반투명으로 보이고 놓인 엔티티와 구별된다 (b) 놓을 수 없는 칸에서 빨갛다 (c) 놓은 엔티티는 불투명 그대로 (d) 미리보기 그림자가 없다 (e) 점 무늬의 진하기(`_Fade`)가 적당하다 | 수동(Unity Editor) | 확인 |

## 6. 검증 데이터
- **EditMode**
  - E1: `Shader.Find("Shader Graphs/SG_DitherFade")`가 있고 `_BaseColor`, `_BaseMap`, `_Fade` 속성을 가진다.
  - E2: `ArtManifest.IdForEntity`의 모든 엔티티 ID에 대해, 카탈로그 프리팹의 모든 렌더러 재질 칸이 `TryGetPreviewMaterial`로 대응을 찾는다(새 아틀라스가 빠지면 실패).
  - E3: 디더 재질 4개가 모두 `_Fade` = `PreviewFade`, `_BaseColor` 흰색.
- **PlayMode** (`EntityPlacementUiTests`에 추가)
  - P1: 미리보기의 모든 렌더러 재질의 셰이더가 `SG_DitherFade`이고 그림자를 드리우지 않는다.
  - P2: 놓을 수 없는 칸의 미리보기는 `_BaseColor`(속성 블록)가 `UiTheme.PreviewBlocked`이다. 기존 `PreviewBlocked` 시험은 그대로.
  - P3: 클릭으로 놓은 엔티티의 렌더러는 디더 셰이더가 아니고(원래 재질), 미리보기를 만든 뒤에도 원래 재질 에셋의 셰이더와 색이 바뀌지 않는다.
- 불변식: 재질 에셋은 `Build Preview Materials` 메뉴 밖에서 수정되지 않는다(`sharedMaterial`의 속성을 코드에서 쓰지 않는다).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 디더 진하기 `PreviewFade` | 0.6(사람 점검 2026-12-07, 0.4는 너무 옅음) | 재질 생성 메뉴의 상수 → 각 재질의 `_Fade` |
| 재질 폴더 | `Assets/Art/Materials/Preview/` | 재질 생성 메뉴의 상수 |

## 8. Open Questions
없음. 결정 기록(2026-12-07): (1) 방법은 FM `SG_DitherFade` + Shader Graph 창에서 `_BaseColor` 추가(가). (2) 빨간 틴트는 유지한다.

## 9. 제약
- Core 변경 없음. 새 패키지 없음(Shader Graph는 URP에 이미 포함).
- `.shadergraph`, `.mat`, `.asset`을 텍스트로 편집하지 않는다. 그래프는 사용자가 Shader Graph 창에서, 재질과 카탈로그는 Editor 메뉴로 만든다. `.meta`는 Unity가 만든 것을 그대로 커밋한다.
- 미리보기 이외의 렌더러 재질을 바꾸지 않는다. 원래 재질 에셋의 속성을 런타임에 쓰지 않는다.
- 시각 오브젝트 생성은 여전히 `ArtManifest.Create`로만 한다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `b42136a`(docs), `1ff49b4`(feat: 커서 미리보기를 디더 반투명으로 그리기)
- 검증(2026-12-07): `test-core.ps1` 837/837, EditMode 1044/1044, PlayMode 118/118. PlayMode 첫 실행에서 P3가 실패했는데, 다시 만들 때 `Destroy`로 지운 옛 미리보기가 같은 프레임에 남아 있어서였다(시험이 한 프레임 넘긴 뒤 훑도록 고침, 단언은 그대로).
- 사람 점검(2026-12-07): (a)(b)(c) 확인, (e)는 0.4가 너무 옅어 0.6으로 바꾼 뒤 확인. (d) 그림자는 커서 원판에 가려 눈으로 보기 어려워 PlayMode 시험 P1(`ShadowCastingMode.Off`)로 확인했다.
- 대화 모드 작업이라 `/goal`은 쓰지 않는다. GO 후 단계: ① 셰이더 복사 → 사용자 그래프 수정(§4.2) → 조건 1 확인 → ② 메뉴, 카탈로그, `ApplyPreviewLook`, 시험 → 사용자가 메뉴 실행 → 시험 → 사람 점검.
