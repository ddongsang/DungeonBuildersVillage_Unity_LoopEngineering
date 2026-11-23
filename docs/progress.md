# progress.md — 현재 진행 상황

> 세션 시작 때 가장 먼저 읽는다. 루프 모드에서는 매 `/goal` 종료 시 에이전트가 갱신하고, 대화 모드에서는 사용자 승인 후 갱신한다.
> 짧게 유지한다: Recently done은 최근 7개만 두고 나머지는 `docs/progress-archive.md`로 옮긴다(아카이브는 세션 시작 때 읽지 않는다). 규칙은 `end-of-day` 스킬 참고.

## Current focus
M1~M5, M5.1 구현과 수동 점검 완료. M5.1 점검 중 나온 UX 피드백(미니맵 쿼터뷰/고정 박스/확대/드래그, 좌클릭 이동, 빈 슬롯 3칸)도 반영했다. 명세 `m5-1-editor-ux.md`도 같은 변경으로 갱신했다. P-M5.1-1도 승인되어 `decisions.md`로 옮겼다(`PROPOSALS.md`는 비었다). 남은 것: 완료된 명세의 `_archive/` 이동, M4 수동 점검.

## Recently done
- 2026-11-23: M5.1 수동 점검과 UX 개선(대화 모드). 편집 도구에서 좌클릭 드래그(5px 이상) = 카메라 이동, 제자리에서 떼면 편집(`IEditorPointer.ReleasedThisFrame`, `EditorCameraRig.ClickConfirmed`). 미니맵: 45도 + 0.6 눌러 쿼터뷰로 그림, 고정 박스(가로 240), `+`/`-` 확대(칸 12~36px), 초점은 활성 방 + 실수 이동량이라 확대에 안 흔들리고 드래그가 부드러움(감도 0.75, `RectMask2D`), 방 선택/추가 때 초점이 카메라와 같은 속도로 수렴(`TickMinimap`), 방 추가용 빈 슬롯은 기존 방에서 맨해튼 3칸 이내만, N/S/W/E 버튼은 없애고 `N` 표시만. 사용자가 `scripts/test-unity.ps1`의 `-Wait`를 `WaitForExit`로 고쳐(컴파일러 서버 `dotnet.exe`가 10분 남아 지연되던 문제) EditMode가 57초로 단축. 검증: `test-core.ps1` 608/608, EditMode 685/685, PlayMode 26/26(exit 0), 사용자가 에디터에서 직접 확인. 변경 상수는 모두 [임시](`DragSensitivity`, `ZoomStep`, `DragThresholdPixels`, `EmptySlotReach` 등).
- 2026-11-23: M5.1 에디터 사용성 `/goal`(반복 1회, Sonnet 5.5, 승격 없음, 시작 때 주간 사용률 41%, 끝 43%) 완료. Core: 방 `layout`(`LayoutData`, Reader/Writer/Validator `LayoutOutOfRange`/`DuplicateRoomLayout`, `DungeonLayout.Resolve`), `DungeonEditor`(`AddRoom(슬롯)`, `SetRoomLayout`, `PlaceEntity` 자동 1:1 연결 + `EditResult.AutoLinkedId`, `InvalidLayout`, 모든 방이 슬롯을 갖는 불변), 퍼징에 새 명령 추가. Unity: `EditWorld`, `EditorCameraRig`(Pan/가운데 버튼/휠/핀치/두 손가락, 부드러운 이동), `ConnectionLabels`, `MinimapLayout`+`EditorMinimap`, 다중 방 `EditGridView`(카메라 밖 방 생략, 활성 방 밝게, 월드 라벨), `IEditorPointer` 확장(터치), `EditorBootstrap`/`EditorUi` 연동. 검증: `test-core.ps1` 608/608(+38), 순수성/Unity 규칙 복제 점검 출력 없음, `test-unity.ps1` EditMode 681/681(exit 0), PlayMode `total=23 passed=23 skipped=0`(exit 0, 새 시나리오 9개 포함). 기존 테스트 1개(`SwitchTargetsTool_...`)는 자동 연결로 시작 상태가 바뀌어 기대값을 명세 §4.3에 맞춰 수정. §6 수동 점검은 사람 확인 필요. 커밋 `03bd94a`, `b024c0e`(Core), `6554b41`, `48f04c4`(Unity).
- 2026-11-23: M5 수동 점검 완료(대화 모드). 폭탄/폭탄벽/적/보스 포함 동작 확인. 점검 중 진행 중인 링크/스위치 작업이 방 전환 때 취소되던 문제를 고침(`EditorBootstrap`, PlayMode 14/14). 쿼터뷰에 맞춰 키 배치를 45° 회전(`IPlayerInput`, 카메라 요 변경은 탑다운 느낌이라 보류). 결정: 방 `layout` 파일 저장, 스위치-도어 자동 연결 1:1(던전 전체, 먼저 놓은 것부터), 모든 방 동시 그리기, Pan 도구 + 핀치/휠 + 두 손가락 이동, 미니맵으로 아무 빈 슬롯에 방 추가, 방 프리셋은 별도 마일스톤. `m5-1-editor-ux.md` 초안 작성.
- 2026-11-21: M5 에디터 `/goal`(반복 1회, Sonnet 5.5, 승격 없음, 시작 때 주간 사용률 30%, 끝 32%) 완료. Core(`Core/Dungeon/Edit`): `DungeonEditor`(명령 기반 편집, undo 100단계, 솔버 지원 요소만, 편집 불변식), `EditorToolController`(2단계 클릭), `ClearProof`+JSON+`ClearProofVerifier`(재생 검증), `DungeonBudget`, `DungeonSaver`(검사 순서 고정, 실패 환불), `IDungeonStorage`/`MemoryDungeonStorage`/`StorageKey`, `DungeonDrafts`, `DungeonSession.History`. Unity(`Scripts/Unity/Edit`): `EditorBootstrap`, `EditorUi`(uGUI, 코드로 생성), `EditGridView`, `EditPointer`(화면→칸), `FileDungeonStorage`, `UnityClock`, `EditorSandbox`, `PlayBootstrap.ClearedProof`, `ArtManifest` ID 4개, `Assets/Editor/EditorSceneMenu.cs`(메뉴 `DBV/Create Editor Scene`, 아직 실행 안 함). 검증: `test-core.ps1` 570/570(+196, 커밋 뒤 no-op 테스트 1개 추가), 순수성/Village-Dungeon 비참조/Unity 규칙 복제/CreatePrimitive 점검 출력 없음, `test-unity.ps1` EditMode 609/609(exit 0, no-op 테스트 추가 뒤 재실행), PlayMode `total=13 passed=13 skipped=0`(exit 0, 에디터 시나리오 7개 포함, 포인터 경로 테스트도 실행됨). 조건 16(수동 점검)은 사람 확인 필요. 커밋 `cac4013`(Core), `b43e275`(Unity).
- 2026-11-21: M5 에디터 명세 확정(대화 모드). 클리어 증명은 입력 리플레이 사이드카(저장 때 재생 검증, 해시 없음), 비용은 저장 시 총액 차감(재저장은 증가분만, 환불 없음), Core 편집 모델 + 최소 UI, 로컬 파일 저장, 샌드박스 원장. 솔버 `Unknown`도 증명이 있으면 저장 허용. `m5-editor.md`, `LOOPS.md`의 M5 `/goal`, `decisions.md` ADR 1건. 코드와 테스트는 변경 없음.
- 2026-11-20: P-M4-1 반영(대화 모드). 사용자가 `DBV.Unity.PlayTests.asmdef`의 `includePlatforms`를 `[]`로 수정한 뒤 `test-unity.ps1 -Platform PlayMode`가 `total=6 passed=6`(exit 0)으로 통과해 M4 조건 10 충족. 이제 자동 조건 1~10은 모두 충족이고 11(수동 플레이 점검)만 남음.
- 2026-11-20: M4 Unity 뷰 `/goal`(반복 1회, Sonnet 5.5, 승격 없음, 시작 때 주간 사용률 17%) 대부분 완료, PlayMode 조건(10)만 asmdef 수정이 필요해 "사람 결정 필요"로 종료. Core: `DungeonSession`/`PlayerMotion`/`SessionTypes`(`Core/Dungeon/Play`), `PuzzleModel`에 읽기 전용 접근자, `AssemblyInfo.cs`(`InternalsVisibleTo("DBV.Core.Tests")`). 콘텐츠 `Assets/Content/Dungeons/first_dungeon.json`(방 3개, 솔버 Solvable). Unity: `ArtManifest`(ID 17개, `ASSET_REQUESTS.md` 항목 추가), `QuarterViewCamera`/`RoomLayout`, `RoomView`/`ViewState`, `IPlayerInput`, `PlayBootstrap`, `ViewObjects`, `Assets/Editor/PlaySceneMenu.cs`(메뉴 `DBV/Create Play Scene`, 아직 실행 안 함). 검증: `test-core.ps1` 374/374(+54), 세션-솔버 일치/모션/콘텐츠 테스트 통과, 순수성 점검과 Unity 쪽 규칙 복제 점검 출력 없음, `test-unity.ps1` EditMode 391/391(exit 0). **미충족**: `-Platform PlayMode`는 `total=0`(PlayTests asmdef가 Editor 전용, PROPOSALS P-M4-1). 시나리오 테스트 6개는 EditMode 실행에서 통과 중. 수동 점검표(조건 11)는 사람 확인 필요. 커밋 `5c8d46f`, `66a0165`.

## Next up
- [ ] `git push` (사용자가 직접). `origin/master`는 `f9601b1`이고 이후 커밋은 푸시 전
- [ ] `docs/specs/m1-dungeon-core.md` §10 구현 커밋(`63f9f51`) 기록과 명세 상태 갱신(구현이 끝나면 `_archive/`)
- [ ] `docs/specs/m3-economy.md` §10 구현 커밋 기록(`ce0e5cc` 및 이번 커밋)과 `_archive/` 이동
- [ ] M4 수동 플레이 점검(명세 §6 점검표): 메뉴 `DBV/Create Play Scene` 실행 → `PlayScene` 재생. 조작감, 쿼터뷰 각도, 벽 가림 확인. `ProjectSettings/SceneTemplateSettings.json`이 Unity가 만든 미추적 파일로 남아 있음(커밋 여부 결정)
- [ ] M5/M5.1 명세 `_archive/` 이동(`m5-editor.md`, `m5-1-editor-ux.md`). 방 프리셋은 별도 마일스톤
- [ ] 방 이동 UI(슬롯 바꾸기): Core `SetRoomLayout`은 있으나 UI가 없어 잘못 놓은 방을 옮길 수 없다. 방 프리셋과 함께 검토
- [ ] `docs/specs/m4-unity-view.md` §10 구현 커밋(`5c8d46f`, `66a0165`) 기록과 `_archive/` 이동
- [ ] 던전 확장 싱크 설계(낭비 봇 소비 비율 재적용 조건, `ECONOMY.md` §5 낭비 봇 항목)
- [ ] `docs/specs/m2-solver.md` §10 구현 커밋(`8efd8fe`) 기록과 명세 `_archive/` 이동
- [ ] 첫 무인 루프에서 남은 프롬프트 확인 후 Bash/PowerShell 허용 목록 보강(`Set-Location ...; powershell -File ...`처럼 이어 붙인 명령이 규칙에 안 맞았을 가능성). `.claude/**`가 deny라 사용자가 직접 편집

## Blocked / Open questions
- Git LFS / `.gitattributes` 미설정. 바이너리 아트가 들어오기 전에 결정 필요.
- 루프 중 5시간 한도 도달 후 자동 재개가 이 환경에서 동작하는지 미검증(FM에서는 동작했다고 함).
- 낭비 봇의 무한 누적(최대 레벨 이후)은 던전 확장 싱크가 들어올 때까지 검증하지 않음(`decisions.md` 2026-11-19).
- 아직 시험하지 못한 것: 에디터 열림 검사(코드 10), `deny` 규칙(`ask`에서 이전)과 `.meta` 편집 차단, 마감 도달, 5시간 한도 재개. 확인됨: 스킬 호출, 세션 가드, 자동 커밋, Unity 배치 테스트, 반복 사이 가드(2회).
- M1 루프 중 `RoomGraph.cs` 쓰기가 "permission request aborted"로 1회 취소됨(`acceptEdits` 설정에도 발생. 세션 권한 모드 선택기가 프로젝트 `defaultMode`를 덮어쓰는 것으로 의심). `defaultMode`는 `auto`로 바꿨다. 다음 루프 전에 새 세션 선택기가 "자동"으로 시작하는지 확인하고, 아니면 `/goal` 전에 직접 바꾼다.
- `ProjectSettings/URPProjectSettings.asset`(Unity가 URP 업그레이드 창 뒤 바꾼 것으로 보임)와 미추적 `Assets/Scenes/EditorScene.unity`의 커밋 여부 결정 필요.
- UI 라벨 언어(영문)와 던전 이름 입력은 UI 전반을 다룰 때 함께 정한다(`m5-editor.md` §7).
- `docs/PROPOSALS.md` 생성됨. `docs/BLOCKED.md`, `docs/reports/`는 아직 없음

## Notes for future me
- 방 프리셋은 M5.1 뒤 별도 마일스톤. `layout`은 에디터/미니맵 전용이고 플레이, 솔버, 비용, 증명에는 영향이 없다(`m5-1-editor-ux.md` §4.1). 키 배치는 `IPlayerInput`(W=동, D=남, S=서, A=북, 방향키/패드 동일).
- M5 구조: 편집/예산/증명/저장 게이트는 `Core/Dungeon/Edit`. 증명은 던전 해시 없이 저장 때마다 재생으로 판정한다. Unity 테스트 플레이는 `PlayBootstrap.ClearedProof`(클리어 이동까지의 기록, 같은 틱에 시작된 다음 이동은 뺌)를 쓰고, `DungeonSession.History` 전체를 `ClearProof.FromSession`으로 만들면 키를 계속 누를 때 `TrailingMoves`로 거부될 수 있다. 저장소 키는 `[A-Za-z0-9_-]{1,64}`만 통과, Unity는 마을 연결 전까지 샌드박스 원장(Wood/Stone 1000)을 쓴다. Unity 파일에 `Resources`를 쓰려면 `UnityEngine.Resources`와 겹치므로 `using CoreResources = DBV.Core.Economy.Resources;`를 쓴다. Unity 코드를 새로 쓸 때 `DungeonSolver|PuzzleModel|DungeonValidator|DungeonCosts|TryDebit|.Credit(` 문자열은 주석에도 쓰지 않는다(조건 13 점검 패턴).
- M4 구조: 플레이 규칙은 `Core/Dungeon/Play/DungeonSession`(`PuzzleModel` 감쌈), 실시간은 `PlayerMotion`(정수 틱, `TicksPerCell`=10 [임시]). Unity는 `PlayBootstrap`이 `FixedUpdate`로 틱하고 도착 이벤트 때만 화면을 바꾼다(`ViewState`가 화면에 반영한 상태를 따로 보관). 모든 시각 요소는 `ArtManifest` ID. PlayMode 테스트는 `AutoTick=false` + `Tick(held)`. `PuzzleModel`은 `InternalsVisibleTo("DBV.Core.Tests")`로 테스트에 공개돼 있다.
- PlayMode 테스트 asmdef는 `includePlatforms: []`여야 `-Platform PlayMode`가 테스트를 찾는다(Editor 전용이면 `total=0`인데 종료 코드 0이라 `total`을 확인할 것). 그러면 그 테스트는 EditMode 실행에서 빠진다.
- `.claude/settings.json` 규칙 때문에 `Edit(/scripts/**)`로 고쳤다(앞의 `/`가 루트 고정). `Edit` 패턴이 `Assets/Scripts`까지 매치되는지 새 `deny` 추가 때 확인.
- `.claude/settings.json`의 `Edit` 패턴은 Windows에서 대소문자를 구분하지 않고 어느 깊이에서든 매치된다(`scripts/**`가 `Assets/Scripts/**`까지 막았음). 루트 폴더만 막으려면 `/scripts/**`처럼 앞에 `/`를 붙인다. 새 `deny`를 넣을 때 `Assets` 하위와 겹치는지 확인한다. 새 `Assets/Scripts` 쓰기는 M4 루프에서 처음 시험된다.
- Core 테스트는 dotnet `net10.0`에서 돈다. Core는 `LangVersion 9.0` 유지. 최종 API 호환 확인은 Unity 테스트.
- 루프 세션 상태는 `Logs/loop/session.json` (`CLAUDE.md`의 "Loop session guard" 참고).
- Unity 배치모드 테스트 결과는 `Logs/cli/unity-<Platform>-results.xml`. 에디터가 열려 있으면 `test-unity.ps1`이 코드 10으로 끝나며, 10/11/198은 "실행 못 함"이라 3연속 실패 카운트에 넣지 않는다.
- Newtonsoft 버전은 Unity 패키지(3.2.1 = 13.0.2)와 `.csproj` `Newtonsoft.Json`을 항상 같게 유지한다. Unity 패키지 버전을 올리면 번들 DLL 버전을 확인해 `.csproj`도 맞춘다.
- 링크는 끝점 칸에 들어가면 자동 이동한다(선택 행동 아님). 낙하는 바닥 칸의 `oneWay` 링크다. 후속 기믹(색깔 문, 갈고리, 수위)은 스키마, 명세, 샘플, 솔버 규칙 순서로 추가한다. 모델에 링크 `OneWay`와 `ItemBomb`이 있다(M1에서 추가). `RoomGraph`는 방향을 따르고 존재하지 않는 방 id는 `ArgumentException`.
- Core 테스트에서 컬렉션 부정 단언은 `Has.None.EqualTo`를 쓴다(`Does.Not.Contain(enum)`은 Unity NUnit에서 컴파일 안 됨). 테스트에서 샘플 텍스트를 비교할 때는 줄바꿈을 `\n`으로 정규화한다(autocrlf). 샘플은 `Assets/Tests/Core/Samples/dungeon/`, 생성 스크립트는 커밋하지 않았다(샘플 자체가 원본).
- 이 환경에서 Bash 도구로 `.ps1`을 직접 실행하면 실행 정책에 막힌다. PowerShell 도구로 `powershell -File scripts/...`를 쓴다. `test-unity.ps1`은 Unity 프로세스만 기다리도록 고쳐져(2026-11-23) EditMode+PlayMode가 합쳐 1~2분이다. 첫 실행이나 대량 임포트는 더 걸릴 수 있어 백그라운드로 돌려도 된다.
- 경제 구조: 수치는 `Core/Economy/EconomyTable.cs` 한 곳(허용 범위 상수 포함, 사람 소유). 마을 클래스는 `VillageModel`(네임스페이스 `DBV.Core.Village`와 이름 충돌을 피하려고). 마을 생산/비용은 계산식이 아니라 레벨 표 배열(`EconomyTable.*PerHour`, `*LevelCostWood`)이고 최대 레벨은 표 길이. 시뮬레이터는 `Core/Simulation`, 범위 판정은 `EconomySimulator.Judge`(낭비 봇 소비 비율은 `Judged=false`로 INFO만 표시). 실제 시뮬레이션이 범위 안인지는 `RealSimulation_AllJudgedChecksPass`가 보호. `test-unity.ps1`이 198로 끝나면 Unity Hub 로그인을 확인한다. Village와 Dungeon은 Economy만 참조하고 파일 안에 서로의 네임스페이스 문자열도 쓰지 않는다(점검 패턴에 걸림). 시뮬레이터 리포트는 `Report_ContainsSectionsAndAllBots` 테스트 출력에서 볼 수 있다.
- 시작/목표/연결 위치가 벽 위인지, 연결이 문 엔티티와 맞는지 같은 의미 검증은 Validator가 아니라 솔버(M2) 범위다.
- 문서 구조: `docs/design/`(기획, 사람 소유), `docs/specs/`(구현 명세, 루프의 입력, 구현이 끝나면 `_archive/`), 운영 문서는 `docs/` 루트. 경로는 `docs/design/GDD.md`처럼 전체 경로로 적는다. `ops/` 폴더는 `BLOCKED.md`와 `reports/`가 늘면 그때 검토.
- 파일을 `git mv`한 뒤 `git add`에 옛 경로를 넣으면 명령 전체가 실패한다(`pathspec ... did not match`). 커밋 전에 `git add`의 종료 코드와 `git diff --cached --stat`로 스테이징 목록이 계획과 같은지 확인한다.
- 솔버 구조: 규칙은 `Core/Dungeon/Solver/PuzzleModel.cs` 한 곳(상태는 int[]: 방,x,y,열쇠,보스열쇠,폭탄,블록 위치,해제 비트). 새 기믹(갈고리, 색깔 문)은 스키마, 명세, 샘플, `PuzzleModel` 순서로 추가한다. 샘플 manifest는 Newtonsoft로 읽는다(테스트 asmdef에 참조 추가됨, 결정 기록 참고). Bash heredoc이 한글/따옴표 섞인 긴 코드에서 깨지면 Write 도구를 쓴다.
- M5.1 구조: 슬롯 좌표/배치는 Core(`DungeonLayout`, 편집기 불변), 월드 좌표는 `EditWorld`(슬롯 18x14 [임시], 방은 슬롯 중앙), 카메라는 `EditorCameraRig`(줌 4~60 [임시]), 방 뷰는 방 키가 바뀐 방만 다시 만들고 카메라 밖 방은 만들지 않는다. PlayTests asmdef는 UnityEngine.UI를 참조하지 않으므로 UI 클릭은 `EditorMinimap.InvokeRoomButton/InvokeSlotButton` 훅으로 시험한다. 새 `IEditorPointer` 구현은 터치/휠/가운데 버튼/`ReleasedThisFrame` 멤버도 채워야 한다(편집 클릭은 뗄 때 확정). 미니맵은 초점 = 활성 방 + 이동량(실수, `MinimapLayout.Build`가 경계로 잘라 `PanX/PanY`로 돌려줌), 정수 기준점이 같으면 다시 만들지 않고 소수 오프셋만 갱신(`EditorMinimap.SetOffset`). 확대는 칸 크기만 바꾼다.
