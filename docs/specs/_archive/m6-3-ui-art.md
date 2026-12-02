# M6.3 UI 정리와 아트 적용 준비 — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-12-02
> 대화 모드로 구현했다(단계마다 사용자 점검). 구현 커밋은 §10.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [ ] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8) — **열린 결정 있음**
- [ ] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [ ] (c) 검증 데이터가 정의돼 있다 (§6)

## 1. 목적
지금 UI는 기능 확인용(영문 라벨, Unity 내장 폰트, 화면마다 제각각인 배치)이고 시각 요소는 모두 프리미티브 플레이스홀더다. 이 명세는 (1) UI의 언어·폰트·공통 부품을 한 곳으로 모으고, (2) 사람이 준비한 아트가 들어왔을 때 코드 변경 없이 연결되는 경로를 만든다.

## 2. 범위
- **포함**
  - UI 문자열 한 곳 모으기(`UiText` 표) + 한글 폰트 연결 경로
  - 화면 공통 부품 정리(버튼/패널/대화창 규격을 `UiKit` 한 곳으로)
  - `ArtManifest`가 프리팹 참조를 지원하도록 확장(프리미티브는 폴백으로 유지)
  - 아트 수급 계획: `ASSET_REQUESTS.md` 우선순위 재정리, 첫 묶음 선정
- **범위 밖**
  - 아트 제작/다운로드(사람 몫, CLAUDE.md Art rules)
  - 새 화면, 새 기능, 규칙 변경(Core 변경 없음)
  - 애니메이션, 사운드, 이펙트
  - 터치/모바일 UI 최적화
  - Git LFS 설정(§8 결정 후 별도 작업)

## 3. 기준 문서
- `CLAUDE.md` Architecture rule 5(ArtManifest ID만 참조), Art rules
- `ASSET_REQUESTS.md`, `ASSET_LICENSES.md`
- `docs/specs/_archive/m5-editor.md` §7(라벨 언어/폰트 보류 항목)

## 4. 규칙과 모델

### 4.1 UI 문자열 (`UiText`)
- 화면에 보이는 모든 고정 문자열은 키로 참조한다(`UiText.Get("village.build")`). 코드에 리터럴 라벨을 직접 쓰지 않는다.
- 표는 코드 상수 딕셔너리 하나(언어별). 외부 로컬라이제이션 패키지는 쓰지 않는다.
- 사용자 입력/외부 유래 문자열(던전 이름, 파일 이름)은 기존대로 `DisplayNames.Sanitize`를 거친다.
- 시험 보호: 표의 모든 키가 모든 언어에 존재, 코드에 남은 리터럴 라벨이 없는지 점검 패턴.

### 4.2 폰트
- 폰트는 `ArtManifest`와 같은 방식으로 ID(`font.ui`)로만 참조한다. 지금 3곳(`EditorUi`, `ShareUiHelpers`, `WorldLabels`)이 각자 내장 폰트를 찾는 것을 한 곳(`UiFonts.Get()`)으로 모은다.
- 폰트 파일은 `Assets/Art/Fonts/`에 둔다(Barlow Condensed Regular/Bold, Noto Sans KR Regular/Bold, 둘 다 OFL). 영문은 Barlow, 한글 글리프는 Noto로 폴백하는 구성은 구현 1단계에서 확정한다. 현재 UI는 레거시 `UnityEngine.UI.Text`이므로 동적 `Font`로 TTF를 직접 쓴다. Noto Sans KR은 파일이 커서 LFS 대상이다.

### 4.3 공통 부품
- `UiKit`에 버튼/패널/대화창/목록 줄 생성을 모으고, 색·여백·글자 크기는 `UiTheme` 상수 한 곳에서 정한다(`[임시]`).
- 기존 화면(에디터, 마을, 공유 팝업, 결과 화면)이 같은 부품을 쓰게 바꾼다. 동작은 바꾸지 않는다.

### 4.4 ArtManifest 확장
- 항목은 `PlaceholderSpec` 또는 `PrefabSpec`(프리팹 경로 + 스케일/오프셋) 중 하나. 조회 결과가 프리팹이면 인스턴스화, 아니면 지금처럼 프리미티브.
- 프리팹 참조는 `ArtManifest` 파일에서만 한다(다른 파일은 ID만). 프리팹 로드가 실패하면 플레이스홀더로 폴백하고 경고를 남긴다.
- `GameObject.CreatePrimitive` 호출은 계속 이 파일에서만 한다.
- 아트 제공 상태는 `ASSET_REQUESTS.md`의 `requested → provided → integrated`로 추적한다. 연결은 `provided`가 된 항목만, 사람이 넣은 뒤에 한다.

### 4.5 아트 첫 묶음 (제안)
한 번에 다 받지 않고 화면 인상이 가장 크게 바뀌는 순서로 묶는다.
1. 타일: `tile.floor`, `tile.wall`, `tile.pit`
2. 플레이어: `player`
3. 엔티티(열쇠/문/스위치/블록/폭탄 벽/리셋 기둥)
4. 마커와 포털 효과
5. UI 폰트(§4.2)와 아이콘

아트 출처는 §8-3의 KayKit 팩이다. 압축을 프로젝트 밖에서 풀어 필요한 모델(fbx)과 텍스처만 `Assets/Art/KayKit/<팩이름>/`에 복사한다(팩 전체를 넣지 않는다: Dungeon Pack만 fbx 422개). 에이전트는 사용자가 이미 받아 둔 로컬 파일을 복사할 뿐 인터넷에서 받지 않는다. `.meta`는 Unity가 만든 것을 그대로 커밋한다.

### 4.6 Git LFS (`.gitattributes` 제안, 적용은 승인 후)
```
*.fbx   filter=lfs diff=lfs merge=lfs -text
*.gltf  filter=lfs diff=lfs merge=lfs -text
*.bin   filter=lfs diff=lfs merge=lfs -text
*.png   filter=lfs diff=lfs merge=lfs -text
*.ttf   filter=lfs diff=lfs merge=lfs -text
*.otf   filter=lfs diff=lfs merge=lfs -text
```
- git-lfs 3.8.1이 이 PC에 설치돼 있다. 첫 아트 커밋 전에 `git lfs install`과 `.gitattributes`를 먼저 적용한다. 히스토리 재작성(`git lfs migrate`)은 쓰지 않고 새 파일부터 적용한다. 이미 추적 중인 PNG가 있으면 먼저 목록을 확인한다.
- GitHub 무료 LFS 저장 한도(약 1GB)가 있어 팩에서 쓰는 만큼만 복사한다. 푸시는 사용자가 한다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 시험 유지 | `powershell -File scripts/test-core.ps1` | 실패 0, 757개 이상 |
| 2 | Unity 시험 유지 | `powershell -File scripts/test-unity.ps1` | 종료 코드 0 |
| 3 | 라벨 리터럴 없음 | 점검 패턴(§6) | 출력 없음 |
| 4 | `UiText` 키 완전성 | EditMode 시험 | 모든 키가 모든 언어에 존재 |
| 5 | 폰트 조회가 한 곳 | `Select-String 'LegacyRuntime\|GetBuiltinResource'` | `UiFonts` 파일 한 곳만 |
| 6 | 프리팹 없는 항목은 폴백 | EditMode 시험 | 프리팹 지정이 없거나 로드 실패 시 플레이스홀더 |
| 7 | `CreatePrimitive`는 `ArtManifest.cs`에서만 | `Select-String` | 그 파일만 |
| 8 | 화면 점검 | 사람 | 에디터/마을/공유 팝업/결과 화면에서 글자 깨짐·넘침 없음 |

조건 8 결과(2026-12-02, 사용자): 기능상 문제 없음.

## 6. 검증 데이터
- 라벨 리터럴 점검: `Assets/Tests/Unity/EditMode/UiLiteralTests.cs`(EditMode). `Assets/Scripts/Unity`에서 `UiText*` 파일과 주석 줄을 빼고, 글자 2개 이상이 이어진 리터럴이 `.text =`, HUD/상태 줄 `Append`, `GUI.*`, `UiKit.Button` 라벨, `SetButtonText`, 이름에 Text/Label/Message/Hint가 든 문자열 상수에 직접 오는 줄을 찾는다. 줄 단위 검사라 변수나 삼항식에 숨긴 리터럴은 잡지 못한다.
- 기존 시험의 기대 문자열(`Cleared! (N moves)` 등)은 값이 바뀔 수 있다. 바꿀 때는 이유를 커밋 메시지에 적는다(언어 결정 때문).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| UI 색/여백/글자 크기 | 현재 화면 값 유지 | `UiTheme` (신규) |
| 기본 언어 | §8-1 결정 전 영문 | `UiText` (신규) |

## 8. 결정과 Open Questions
> 2026-12-01 사용자가 1~5를 정했다. 6, 7은 2026-12-02에 닫았다.
- [x] 1. **UI 언어**: 한글과 영문 둘 다(설정으로 전환). `UiText`는 언어별 표 2개, 키 완전성 시험이 두 표를 모두 본다.
- [x] 2. **폰트**: `D:\Download\Barlow_Condensed,Noto_Sans_KR`(둘 다 OFL). 영문 Barlow Condensed, 한글 Noto Sans KR.
- [x] 3. **아트**: `D:\Download\KayKit_*` 무료 팩(로우폴리). 던전 구조물 `Dungeon_Pack_1.1`(fbx/gltf), 캐릭터 `Adventurers_2.0`, 적 `Skeletons_1.1`, 애니메이션 `Character_Animations_1.1`. 압축 상태이므로 쓸 팩만 푼다.
- [x] 4. **Git LFS**: 설정한다. `.gitattributes` 내용은 §4.6, 적용 전에 diff를 보여 승인받는다.
- [x] 5. **착수 순서**: 아트가 준비됐으므로 UI 정리와 아트 연결을 한 마일스톤으로 하되 단계마다 사용자 점검(§10).
- [x] 6. **팩 라이선스**: 각 팩 `License.txt`를 읽고 `ASSET_LICENSES.md`에 기록(사람 확인). 사용자 확인 완료.
- [x] 7. **아트 매핑**: Dungeon Pack의 어느 모델을 `tile.*`/`entity.*` ID에 쓸지. 에이전트가 후보표를 만들고 사람이 고른다. 확정한 연결표는 `m6-3-art-mapping.md` §8.

## 9. 제약
- Core 변경 없음(`UnityEngine` 격리 유지). 새 패키지 금지(TextMeshPro 전환도 이 명세 범위 밖, 필요하면 `PROPOSALS.md`).
- 기존 동작과 시험 기대값은 언어 결정에 따른 문자열 외에는 바꾸지 않는다.
- 씬/프리팹 YAML은 텍스트로 편집하지 않는다.
- 아트 파일의 출처와 라이선스는 `ASSET_LICENSES.md`에 사람이 기록한다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `8151761`, `5537275`(`UiText` 한/영), `7d683a1`(`UiTheme`), `ba7efdf`(UI 공용 코드 정리), `3a9dae0`(`ArtCatalog`), `2de9bda`(모델 연결), `9ab6a70`(HUD·상태 줄 문구)
- 아트·설정 커밋: `f38944b`(LFS), `c98bf3f`, `40e9082`, `b2e2048`
- 단계(단계마다 사용자 점검): ⓪ LFS 설정 + 폰트/아트 반입(라이선스 기록) ① `UiText`(한/영)+`UiFonts` ② `UiKit`/`UiTheme` 정리 ③ `ArtManifest` 프리팹 경로 ④ KayKit 모델 연결(타일 → 플레이어 → 엔티티 → 마커).
- ⑤ 문구 마무리, ⑥ 화면 점검, ⑦ 문서 정리와 보관(2026-12-02 추가). 무인 루프에는 넘기지 않고 대화 모드로 마쳤다.
