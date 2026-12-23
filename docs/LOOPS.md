# LOOPS — 루프 운영 규칙과 프롬프트

> Claude Code 명령 문법(`/goal`, `/loop`, `/schedule`)은 버전에 따라 다를 수 있으니, 처음 쓸 때 `/help`나 공식 문서로 확인한다.

## 원칙
1. 검증이 먼저다: 센서(`scripts/test-core.ps1`)가 통과하지 않으면 완료가 아니다.
2. 루프는 작은 마일스톤 항목 하나에 건다.
3. 상한을 둔다: 반복 최대 20회, 동일 실패 3연속이면 중단 → `docs/BLOCKED.md`.
4. 아침 점검: 종료 보고, `docs/BLOCKED.md`, `ASSET_REQUESTS.md`, `docs/PROPOSALS.md`를 확인한다.
5. 같은 실수가 반복되면 프롬프트를 늘리지 말고 **테스트/검증기를 추가**한다.
6. 루프가 끝나면(완료/마감/한도/막힘 모두) `end-of-day` 스킬을 루프 모드로 실행한다: `docs/progress.md` 갱신, 어긋남과 선택 사항은 `docs/PROPOSALS.md`, `docs:` 커밋, 종료 보고. 읽기 전용 루프(야간 회귀)는 제외. 아침 점검 때 종료 보고의 "progress.md 갱신/커밋 여부" 한 줄을 확인한다.

## 루프 종류와 쓰임
| 종류 | 쓰임 |
|---|---|
| 목표 기반(`/goal`) | M1 직렬화/검증, M2 솔버, M3 경제 등 완료 조건이 테스트로 정해지는 구현 |
| 시간 기반(`/loop`, 스케줄) | 야간 회귀 테스트, 경제 시뮬레이터 리포트 |
| 턴 기반(대화) | 카메라/연출/재미 판단, 아트 선택 등 사람의 감각이 필요한 일 |

## 시작 전 체크
- Unity Editor가 이 프로젝트를 열고 있지 않은가(Unity 배치 테스트용)
- `git status`가 깨끗한가(git 저장소가 아니면 `git init` 후 첫 커밋)
- `dotnet --version`이 동작하는가(`scripts/test-core.ps1`용, 이 PC는 .NET 10, 테스트 타깃은 `net10.0`)

## `/goal` 프롬프트 형식
루프는 **목적이 달성됐는지**로 끝난다. 시간은 안전장치다. 프롬프트에는 아래를 쓴다.
1. **목적**: 이번 루프가 무엇을 위한 것인지 한두 문장
2. **범위**: 건드릴 폴더/문서, 그리고 **범위 밖**(하지 않을 것)
3. **기준 문서**: 따를 문서와 절(`docs/...`)
4. **완료 조건**: 번호를 붙이고, 각각 **명령 출력으로 판정 가능**하게 쓴다(예: `test-core.ps1` 통과 수). "잘 동작한다"처럼 판정할 수 없는 표현은 쓰지 않는다
5. **제약**: 새 패키지 금지, `[임시]` 값은 상수로 분리 등
6. **상한(선택)**: 반복 횟수, 마감, 주간 한도. 마감을 쓰지 않으면 기본(지시 이후 첫 05:00)이 적용된다. 마감을 쓰면(예: `마감: 16:30`) 그 값이 기본을 대체한다. 주간 한도도 같다: 쓰지 않으면 기본 70%, 쓰면(예: `주간 한도: 90%`) 그 값까지 쓰고 그 값에 닿으면 멈춘다(`CLAUDE.md` 루프 가드)
7. **종료**: `end-of-day` 스킬을 루프 모드로 실행한다

종료 보고는 완료 조건마다 충족/미충족과 근거(명령과 출력)를 적는다. 조건이 하나라도 미충족이면 "완료"라고 쓰지 않는다.

## 프롬프트 모음

### 시범 루프: 던전 모델과 구조 검증기 (M1 일부)
루프 장치(가드, 자동 커밋, `end-of-day`, 권한)가 실제로 동작하는지 함께 확인하는 것이 목적이다. 시작 전에 Unity Editor가 이 프로젝트를 열고 있지 않아야 한다. JSON 직렬화는 라이브러리 결정(새 패키지 금지, Core는 UnityEngine 참조 금지)이 필요해서 이번 범위에서 뺐다.
```
/goal [시범 루프]
목적: 던전 데이터 모델과 구조 검증기(Validator)를 만든다. 동시에 루프 장치(세션 가드, 자동 커밋, end-of-day, 권한)가 실제로 동작하는지 확인한다.
범위: Assets/Scripts/Core/Dungeon (모델, Validator)과 Assets/Tests/Core (테스트)만 건드린다. 범위 밖: JSON 직렬화(라이브러리 결정 필요, 필요하면 docs/PROPOSALS.md에 선택지만 적는다), 솔버, 경제, Unity 쪽 코드.
기준 문서: docs/specs/DUNGEON_SCHEMA.md §1, §2, docs/design/GDD.md §5.
완료 조건:
(1) 던전/방/엔티티/연결/시작/목표를 표현하는 모델이 있고, tiles 범례(# . ~ 등)는 코드의 한 곳에서만 정의한다.
(2) Validator가 §2의 구조 규칙을 구현한다: id 중복, 존재하지 않는 방/엔티티 참조, 범위 밖 좌표, tiles 크기 불일치, 한도 초과(방 수, 방당 엔티티 수, 방 크기, 이름 길이). 한도는 [임시] 상수로 분리한다. 오류는 코드와 경로를 가진 구조화된 목록으로 반환한다.
(3) 규칙마다 정상 샘플 1개 이상과 비정상 샘플 1개 이상 테스트가 있고, 비정상 샘플은 각각 의도한 오류 코드를 낸다.
(4) powershell -File scripts/test-core.ps1 이 통과한다(통과/전체 수를 보고).
(5) powershell -File scripts/test-unity.ps1 이 통과한다. 종료 코드 10/11/198이면 "실행 못 함"과 사유를 보고한다.
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 던전 파일에 cost/upkeep 저장 금지.
상한: 반복 최대 6회. 마감은 기본값을 쓴다.
추가 점검 보고(종료 보고에 포함): session.json 생성과 iteration 수, 가드 검사에서 읽은 주간 사용률, 커밋 목록, end-of-day 실행 여부와 progress.md 갱신/커밋 여부, 권한 때문에 멈춘 지점.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M0 하네스 검증
```
/goal M0 하네스를 검증한다. 완료 조건: (1) powershell -File scripts/test-core.ps1 이 통과한다, (2) scripts/test-unity.ps1 이 통과하거나, 실행 불가면 그 사유를 docs/BLOCKED.md에 적는다, (3) Assets/Scripts/Core 와 Assets/Tests/Core 의 asmdef가 Unity에서 컴파일된다(Unity 로그로 확인). 하네스(csproj, scripts)의 오류는 이 작업에서만 고칠 수 있다. CLAUDE.md의 루프 운영 규칙을 따른다. 종료 시 end-of-day 스킬을 루프 모드로 실행한다.
```

실행 순서: **M1(나머지) → M2, M3 → M4**(M2와 M3는 서로 독립, 어느 쪽이 먼저여도 된다). 각 명세의 §0 점검이 모두 체크된 것을 확인한 뒤 시작한다. 모델: M1과 M3는 기본(Sonnet 5.5), **M2는 Opus 5.5로 시작하는 것을 추천**(CLAUDE.md 승격 기준 a).

### M1 던전 코어(나머지)
명세: `docs/specs/_archive/m1-dungeon-core.md`
```
/goal [M1 던전 코어(나머지)]
목적: 던전 JSON을 엄격하게 읽고 쓰는 계층(Reader, Writer, Loader), 방 그래프(RoomGraph), item_bomb 엔티티, 링크 oneWay 필드를 추가해 GDD M1 완료 조건(왕복 테스트, 알 수 없는 필드/한도 초과 거부)을 만족시킨다.
범위: Assets/Scripts/Core/Dungeon, Assets/Tests/Core(샘플은 Assets/Tests/Core/Samples/dungeon)만 건드린다. 범위 밖: 솔버, 경제, Unity 쪽 코드, 디스크 입출력, 의미 검증, asmdef/csproj/manifest 수정.
기준 문서: docs/specs/_archive/m1-dungeon-core.md (전체, 이 명세의 §4~§6이 세부 규칙), docs/specs/DUNGEON_SCHEMA.md §1, §2.
완료 조건: docs/specs/_archive/m1-dungeon-core.md §5 의 1~7을 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(test-core.ps1 실패 0과 통과 90개 이상, 샘플 테스트, 왕복, prefix 무예외, ItemBomb, Select-String 순수성 점검, test-unity.ps1).
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 한도와 [임시] 값은 DungeonLimits 상수로 분리, 규칙마다 같은 변경에서 테스트 작성. 기대값을 바꿔 통과시키지 않는다. 명세가 틀렸거나 asmdef/csproj 변경이 필요해 보이면 docs/PROPOSALS.md에 쓰고 멈춘다.
상한: 반복 최대 12회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M2 솔버
명세: `docs/specs/_archive/m2-solver.md` · 선행: M1 완료 · 권장 모델: Opus
```
/goal [M2 솔버]
목적: 던전 퍼즐 레이어의 클리어 가능 여부를 판정하는 결정적 솔버를 만든다(해결 가능/불가능/판정 불가).
범위: Assets/Scripts/Core/Dungeon/Solver, Assets/Tests/Core(샘플은 Assets/Tests/Core/Samples/solver)만 건드린다. 범위 밖: 적 이동/전투, 갈고리와 색깔 문, 경제, Unity 쪽 코드, asmdef/csproj/manifest 수정.
기준 문서: docs/specs/_archive/m2-solver.md (전체, §4가 이동 규칙, §6이 샘플 목록), docs/specs/DUNGEON_SCHEMA.md §3.
완료 조건: docs/specs/_archive/m2-solver.md §5 의 1~8을 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(샘플 판정 100% 일치와 해결 가능/불가능 샘플 개수, steps 골든 값, 불가능 사유 매핑, 상한 초과 시 Unknown, 결정성/경로 재생/순서 무관, 순수성 점검, test-unity.ps1).
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 시간은 IClock, 난수 금지, [임시] 값은 상수로 분리. 샘플의 기대값을 솔버 출력에 맞춰 바꾸지 않는다. 샘플이 틀렸다고 판단되면 사유를 docs/PROPOSALS.md에 쓰고 멈춘다. 같은 실패가 2번 나오면 systematic-debugging 스킬을 쓴다.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M3 경제
명세: `docs/specs/_archive/m3-economy.md` · 선행: M1 완료(M2와 독립)
```
/goal [M3 경제]
목적: Ledger, 최소 마을, 던전 비용/유지비/수입(휴면 포함), 경제 시뮬레이터를 만들어 ECONOMY.md 의 불변식과 허용 범위를 자동 판정한다.
범위: Assets/Scripts/Core/Economy, Core/Village, Core/Dungeon(비용과 운영만), Core/Simulation, Assets/Tests/Core만 건드린다. 범위 밖: 방문자 보너스, Gold 주간 한도, 성장 시스템, 건물 3종 이상, Unity 쪽 코드, 저장/불러오기, asmdef/csproj/manifest 수정.
기준 문서: docs/specs/_archive/m3-economy.md (전체), docs/design/ECONOMY.md §2~§6.
완료 조건: docs/specs/_archive/m3-economy.md §5 의 1~10을 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(불변식 6개 테스트, 골든 값, 결정성, Village와 Dungeon 상호 비참조 점검, 순수성 점검, 허용 범위 판정, test-unity.ps1).
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 시간은 IClock, 모든 경제 수치는 EconomyTable 한 곳. docs/design/ECONOMY.md(허용 범위 포함)는 수정하지 않는다. 시뮬레이터가 허용 범위 밖이면 수치와 테스트를 고치지 않고, 측정값과 조정 제안을 docs/PROPOSALS.md에 쓴 뒤 "사람 결정 필요"로 종료한다(명세 §5-9).
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M4 Unity 뷰
명세: `docs/specs/_archive/m4-unity-view.md` · 선행: M1~M3 완료, 명세 §8 사람 선행 작업(asmdef 3개) 완료, 변경 커밋(`git status` 깨끗) · 기본 모델: Sonnet
```
/goal [M4 Unity 뷰]
목적: 던전 1개를 플레이스홀더(프리미티브)로 실시간 플레이할 수 있는 Unity 뷰를 만든다. 규칙은 Core(DungeonSession, PlayerMotion)에 두고 Unity는 그리기, 입력, 쿼터뷰 카메라만 맡는다.
범위: Assets/Scripts/Core/Dungeon/Play, Assets/Scripts/Unity, Assets/Editor(PlaySceneMenu만), Assets/Content/Dungeons, Assets/Tests/Core, Assets/Tests/Unity, ASSET_REQUESTS.md만 건드린다. 범위 밖: 적 AI/전투, 마을 화면, 에디터(M5), 저장, 사운드, undo, asmdef/csproj/manifest/ProjectSettings/scripts 수정, 씬/프리팹 YAML 직접 편집.
기준 문서: docs/specs/_archive/m4-unity-view.md (전체, §4가 규칙, §6이 검증 데이터), docs/specs/_archive/m2-solver.md §4, docs/specs/DUNGEON_SCHEMA.md.
완료 조건: docs/specs/_archive/m4-unity-view.md §5 의 1~10을 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(조건 11은 사람 확인이라 "사람 확인 필요"로 적는다).
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 시간은 틱 정수, [임시] 값은 상수로 분리, 아트는 플레이스홀더와 ArtManifest ID만, 이동 규칙을 Unity에 복제하지 않는다. 기대값을 바꿔 통과시키지 않는다. 명세가 틀렸다고 판단되면 docs/PROPOSALS.md에 쓰고 멈춘다. 같은 실패가 2번 나오면 systematic-debugging 스킬을 쓴다.
반복 순서: Core(세션, 모션) → 콘텐츠 → Unity 뷰 → Unity 테스트. test-unity.ps1은 Unity 코드를 건드린 반복과 마지막 반복(EditMode와 PlayMode 둘 다)에서만 돌린다.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M5 에디터
명세: `docs/specs/_archive/m5-editor.md` · 선행: M1~M4 완료, 변경 커밋(`git status` 깨끗) · 기본 모델: Sonnet. 명세 §4.4(저장 게이트와 보존 법칙)는 CLAUDE.md 승격 기준 (a)에 해당하므로 그 부분만 Opus 서브에이전트 승격 후보(예산 단계에 따름, 최대 3회).
```
/goal [M5 에디터]
목적: 플레이어가 그리드에서 던전을 편집하고, 직접 깬 입력 기록(클리어 증명)으로 검증한 뒤, 건설 비용을 내고 로컬에 저장하는 에디터를 만든다. 규칙은 Core(DungeonEditor, EditorToolController, ClearProof, DungeonBudget, DungeonSaver)에 두고 Unity는 포인터 입력, 그리기, 버튼만 맡는다.
범위: Assets/Scripts/Core/Dungeon/Edit, Assets/Scripts/Core/Dungeon/Play(DungeonSession.History만), Assets/Scripts/Unity, Assets/Editor(EditorSceneMenu만), Assets/Tests/Core, Assets/Tests/Unity, ASSET_REQUESTS.md만 건드린다. 범위 밖: 방 크기 변경, 이름 입력 UI, 마을 화면과 실제 원장 연결(샌드박스 원장 사용), 유지비 정산 연결, 공유/import/export, 서버, 새 기믹, asmdef/csproj/manifest/ProjectSettings/scripts 수정, 씬/프리팹 YAML 직접 편집.
기준 문서: docs/specs/_archive/m5-editor.md (전체, §4가 규칙, §6이 검증 데이터), docs/specs/_archive/m2-solver.md, docs/specs/_archive/m4-unity-view.md §4, docs/specs/DUNGEON_SCHEMA.md, docs/design/ECONOMY.md §3.
완료 조건: docs/specs/_archive/m5-editor.md §5 의 1~15를 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(조건 16은 사람 확인이라 "사람 확인 필요"로 적는다). 조건 15는 PlayMode total이 0이 아님을 함께 보고한다.
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 시간은 IClock, 난수는 IRandom, [임시] 값은 상수로 분리, 아트는 플레이스홀더와 ArtManifest ID만, 편집/예산/증명 규칙을 Unity에 복제하지 않는다. 던전 JSON, 증명 JSON, 저장소 키는 신뢰하지 않는 입력으로 다룬다. 기대값을 바꿔 통과시키지 않는다. 명세가 틀렸다고 판단되면 docs/PROPOSALS.md에 쓰고 멈춘다. 같은 실패가 2번 나오면 systematic-debugging 스킬을 쓴다.
반복 순서: DungeonSession.History → 편집기와 퍼즈 → 도구 컨트롤러 → 증명 → 예산 → 저장 게이트/저장소 → Unity(포인터 변환, 뷰, UI, 저장소, 부트스트랩) → Unity 테스트. test-unity.ps1은 Unity 코드를 건드린 반복과 마지막 반복(EditMode와 PlayMode 둘 다)에서만 돌린다.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M5.1 에디터 사용성
명세: `docs/specs/_archive/m5-1-editor-ux.md` · 선행: M5 완료, 사람이 명세 GO(2026-11-23) · 기본 모델: Sonnet
```
/goal [M5.1 에디터 사용성]
목적: 방 배치 좌표(layout)를 던전 파일에 저장하고, 에디터가 모든 방을 배치대로 동시에 그리며(카메라 이동/줌, 미니맵, 방 추가 위치 선택), 스위치-도어를 놓는 순서만으로 자동 연결하고 번호/링크 라벨로 보이게 한다.
범위: Assets/Scripts/Core/Dungeon(layout, DungeonLayout, Edit), Assets/Scripts/Unity(Edit, ArtManifest, QuarterViewCamera), Assets/Tests/Core, Assets/Tests/Unity, docs/specs(DUNGEON_SCHEMA, m5-editor), docs/PROPOSALS.md, ASSET_REQUESTS.md만 건드린다. 범위 밖: 방 프리셋, 방 크기 변경, 방 이동 UI, 플레이 화면 카메라, 새 기믹, asmdef/csproj/manifest/ProjectSettings/scripts 수정, 씬/프리팹 YAML 직접 편집.
기준 문서: docs/specs/_archive/m5-1-editor-ux.md (전체, §4가 규칙), docs/specs/_archive/m5-editor.md §4.1, docs/specs/DUNGEON_SCHEMA.md.
완료 조건: docs/specs/_archive/m5-1-editor-ux.md §5 의 1~9를 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(§6 수동 점검표는 사람 확인이라 "사람 확인 필요"로 적는다). 조건 7은 PlayMode total이 0이 아님을 함께 보고한다.
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, [임시] 값은 상수로 분리, 규칙(자동 연결, 슬롯 배치)을 Unity에 복제하지 않는다. 기대값을 바꿔 통과시키지 않는다(M5.1 규칙으로 시작 상태가 바뀐 기존 테스트만 이유를 커밋에 적고 고친다). 명세가 틀렸다고 판단되면 docs/PROPOSALS.md에 쓰고 멈춘다.
반복 순서: Core(layout 스키마, 편집 명령, 자동 연결) → Unity 순수 계산(월드 좌표, 카메라 장치, 라벨, 미니맵 모델) → 뷰/UI/부트스트랩 → Unity 테스트.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### M4.1 플레이 뷰 사용성과 밀기 블록 리셋
명세: `docs/specs/_archive/m4-1-play-ux.md` · 선행: M4, M5.1 완료, 사람이 명세 GO(2026-11-24) · 기본 모델: Sonnet (솔버 규칙 변경은 승격 기준 (a)에 해당, 에이전트가 서브에이전트로 승격할 수 있다)
```
/goal [M4.1 플레이 뷰 사용성과 밀기 블록 리셋]
목적: 밀기 블록 리셋 오브젝트(block_reset, 상호작용 키 F)를 스키마, 검증, 솔버, 세션, 클리어 증명, 에디터, 플레이 뷰에 넣고, 플레이 뷰에서 벽 컷어웨이, 문/블록 구분, 방 이동 포털과 라벨로 가림과 식별 문제를 줄인다.
범위: Assets/Scripts/Core(Dungeon, Economy의 비용 표), Assets/Scripts/Unity(Play, Edit, ArtManifest, QuarterViewCamera, IPlayerInput 등 플레이 뷰), Assets/Tests/Core(샘플 포함), Assets/Tests/Unity, docs/specs/_archive/m4-1-play-ux.md(상태와 §10만), docs/specs/DUNGEON_SCHEMA.md(§1, §3의 block_reset 반영만, 사람이 승인함), docs/PROPOSALS.md, ASSET_REQUESTS.md만 건드린다. 범위 밖: 한 수 되돌리기, 카메라 피치/요 변경, 새 아트 제작(플레이스홀더만), 새 기믹, 보스 문 구분, 터치용 F 버튼, 방 이동 UI, asmdef/csproj/manifest/ProjectSettings/scripts 수정, 씬/프리팹 YAML 직접 편집. docs/design/ECONOMY.md는 편집이 막혀 있으므로 block_reset 비용 행(0, 0)은 코드의 비용 표에만 넣고 docs/PROPOSALS.md에 "ECONOMY.md §3에 행 추가 필요"로 적는다.
기준 문서: docs/specs/_archive/m4-1-play-ux.md (전체, §4가 규칙, §6이 검증 데이터), docs/specs/_archive/m2-solver.md, docs/specs/_archive/m4-unity-view.md, docs/specs/_archive/m5-editor.md §4.3~4.4, docs/specs/DUNGEON_SCHEMA.md.
완료 조건: docs/specs/_archive/m4-1-play-ux.md §5 의 1~9를 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(조건 9의 ECONOMY.md 반영은 편집이 막혀 있어 PROPOSALS.md 항목으로 대신하고 "사람 확인 필요"로 적는다. §6 수동 점검표는 "사람 확인 필요"로 적는다). 조건 8은 PlayMode total이 0이 아님을 함께 보고한다.
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, [임시] 값은 상수로 분리(명세 §7), 규칙(리셋, 충돌 처리, 접촉 판정)을 Unity에 복제하지 않고 Core의 PuzzleModel/DungeonSession 하나를 쓴다. 기대값을 바꿔 통과시키지 않는다. 솔버 규칙은 PuzzleModel 한 곳이고 결정적이어야 하며, 이 부분(상호작용 전이, 충돌 시 옮길 칸)은 승격 기준 (a)에 해당한다. 명세가 틀렸다고 판단되면 docs/PROPOSALS.md에 쓰고 멈춘다.
반복 순서: Core 스키마와 검증(block_reset 타입, Reader/Writer/Validator, 방당 1개) → 솔버/PuzzleModel(상호작용 전이, 접촉 판정, 충돌 시 가까운 빈 칸) → DungeonSession(CanInteract/TryInteract, History, BlocksReset 이벤트)과 ClearProof(URDLF)와 검증기 → 에디터(PlaceEntity 제한, 비용 0, 퍼징) → Unity 순수 계산(WallHeight 컷어웨이, 라벨, ArtManifest) → 입력(F)과 PlayBootstrap과 뷰(리셋 기둥, 안내, 포털, 문/블록 구분, 벽 높이 보간) → 에디터 팔레트 → Unity 테스트와 PlayMode 시나리오 → DUNGEON_SCHEMA.md 반영.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```
### 마을 건설 시간 1~2단계 (Core, 시뮬레이터)
명세: `docs/specs/_archive/village-build-time.md` · 선행: 명세와 기획 문서 커밋(`git status` 깨끗), 사람이 명세 GO · 권장 모델: Opus(시뮬레이터 봇과 저장 형식이 결정성 핵심) 또는 Sonnet 시작 후 승격
```
/goal [마을 건설 시간 1~2단계]
목적: 마을 건물의 건설/업그레이드에 건설 시간을 둔다. 시작 때 비용을 내고, 시간이 끝나면 완료 대기가 되며, 완료 호출(TryCompleteBuild)로만 레벨이 오른다. 저장 형식은 schemaVersion 3(v1, v2 읽기 유지), 시뮬레이터 봇은 건설 슬롯(동시 1개)을 쓰도록 바꾸고 허용 범위를 재측정한다. 이 루프가 끝났을 때 게임(Unity) 동작은 지금과 같아야 한다(임시 다리, 명세 §4.5).
범위: Assets/Scripts/Core/Economy, Core/Village, Core/Simulation, Assets/Tests/Core, 임시 다리용 Assets/Scripts/Unity/Village/VillageGame.cs와 VillageHud.cs(명세 §4.5의 변경만), docs/PROPOSALS.md만 건드린다. 범위 밖: 진행 바, 완료 아이콘, 월드 클릭, 알림 등 화면(3단계, 대화 모드), 시간 단축, 던전 건설, docs/design/ 수정, asmdef/csproj/manifest/ProjectSettings/scripts 수정.
기준 문서: docs/specs/_archive/village-build-time.md (전체, §4.1~4.5가 규칙, §6이 검증 데이터), docs/design/ECONOMY.md §2~§5, docs/decisions.md 2026-12-15.
완료 조건: 명세 §5의 1~7을 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(조건 3은 1~2단계 기준으로 일치가 VillageGame.cs뿐, 조건 5와 6은 Unity 동작 변화 없음의 확인, 조건 6은 PlayMode total이 0이 아님을 함께 보고). 조건 8은 3단계의 사람 점검이라 "해당 없음(3단계)"으로 적는다.
제약: Core는 UnityEngine 참조 금지, 새 패키지 금지, 시간은 IClock, [임시] 값은 EconomyTable 한 곳, 규칙마다 같은 변경에서 테스트 작성. 기대값을 바꿔 통과시키지 않는다(변경 허용은 명세 §6의 목록만, 이유를 커밋 본문에 적는다). 시뮬레이터가 허용 범위 밖이면 수치, 건설 시간 표, 범위, 테스트를 고치지 않고 측정값과 원인과 조정 제안을 docs/PROPOSALS.md에 쓴 뒤 "사람 결정 필요"로 종료한다(명세 §8). 같은 실패가 2번 나오면 systematic-debugging 스킬을 쓴다.
반복 순서: 건설 시간 표와 BuildTimeTable → VillageModel 건설 상태와 T1~T11 시험 → VillageSnapshot/VillageSave v3와 S1~S4 시험 → 임시 다리(Unity 컴파일) → 시뮬레이터 봇과 리포트 → 재측정과 판정. test-unity.ps1은 임시 다리 반복과 마지막 반복(EditMode와 PlayMode 둘 다)에서만 돌린다.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### 전투와 화면 (GDD M6.5)
명세: `docs/specs/_archive/combat-and-look.md` · 선행: 문서와 아트 커밋(`git status` 깨끗), Unity Editor 닫기 · 권장 모델: Opus
```
/goal [전투와 화면]
목적: 다른 사람에게 테스트를 맡길 수 있게, 칸 이동과 "닿으면 적 제거"를 자유 이동과 실시간 전투로 바꾸고 방 컨셉, 모델, 빛, UI를 다듬어 Windows 빌드를 만든다.
범위: Assets/Scripts/Core/Dungeon, Assets/Scripts/Unity, Assets/Editor, Assets/Tests, Assets/Art(이미 넣은 파일의 임포트 설정, 생성되는 카탈로그/머티리얼/애니메이터), docs/specs/_archive/combat-and-look.md(상태와 §10), docs/specs/DUNGEON_SCHEMA.md(theme, §3 적 규칙), docs/TESTER_GUIDE.md, docs/PROPOSALS.md, docs/BLOCKED.md, ASSET_REQUESTS.md. 범위 밖: 명세 §2의 "범위 밖"과 §9의 변경 금지 파일.
기준 문서: docs/specs/_archive/combat-and-look.md 전체(§4가 규칙, §6이 검증 데이터, §8은 결정 완료).
완료 조건: 명세 §5의 1~8을 모두 만족하고, 각각을 명령 출력으로 판정해 종료 보고에 적는다(PlayMode total이 0이 아님을 함께 보고). 사람 점검 항목(조작감, 난이도, 보기)은 "사람 확인 필요"로 적고 점검 순서를 함께 쓴다.
반복 순서: 명세 §2의 A(자유 이동) → B(전투) → C(방 컨셉) → D(모델, 동작, 빛) → E(UI) → F(빌드). 앞 단계의 test-core.ps1이 실패하면 다음으로 가지 않는다. 단계마다 커밋하고, Unity 쪽이 바뀐 단계는 test-unity.ps1도 통과시킨다.
막힘 처리: D나 E에서 아트가 맞지 않으면(동작 리깅 불일치 등) 코드 효과나 플레이스홀더로 두고 ASSET_REQUESTS.md에 적은 뒤 다음으로 간다.
승격: 자유 이동과 클리어 증명 연결, 전투 결정성은 기준 (a)에 해당한다.
상한: 반복 최대 20회. 마감은 기본값을 쓴다.
종료: end-of-day 스킬을 루프 모드로 실행한다.
```

### 야간 회귀 (M2 이후)
```
/loop 매일 새벽에 test-core.ps1 을 실행하고, 실패하면 원인을 docs/BLOCKED.md 에 요약하되 코드를 수정하지 않는다. 경제 시뮬레이터 리포트를 docs/reports/ 에 날짜별로 저장한다.
```

## 권한 설정
- 권한 규칙은 `.claude/settings.json`에 적용되어 있다(allow/ask/deny). 변경 이력과 이유는 `docs/decisions.md`의 권한 설정 항목을 본다.
- 무인 루프에는 비용/시간 상한을 반드시 둔다(마감 시각, 주간 70%). `CLAUDE.md`의 "Loop session guard"를 본다.
