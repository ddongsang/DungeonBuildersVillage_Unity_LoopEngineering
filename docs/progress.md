# progress.md — 현재 진행 상황

> 세션 시작 때 가장 먼저 읽는다. 루프 모드에서는 매 `/goal` 종료 시 에이전트가 갱신하고, 대화 모드에서는 사용자 승인 후 갱신한다.
> 짧게 유지한다: Recently done은 최근 7개만 두고 나머지는 `docs/progress-archive.md`로 옮긴다(아카이브는 세션 시작 때 읽지 않는다). 규칙은 `end-of-day` 스킬 참고.

## Current focus
M1 던전 코어(`63f9f51`)와 M2 솔버(`8efd8fe`) 완료. 다음은 M3 경제 `/goal`(Sonnet, M2와 독립)과 PROPOSALS P-M2-1 검토.

## Recently done
- 2026-11-18: M2 솔버 `/goal` 완료(반복 1회, Sonnet 5.5, 승격 없음). `DungeonSolver`(BFS, 최단 경로, 상태 수/`IClock` 시간 상한 시 Unknown), `PuzzleModel`(이동 규칙 한 곳), `SolverOptions`/`SolveResult`, `Replay`, 샘플 16개(해결 가능 7, 불가능 7, 판정 불가 2)와 manifest, 테스트 160개 추가. `test-core.ps1` 281/281, `test-unity.ps1` 281/281(exit 0), 순수성 점검 출력 없음. `multi_room_boss` 골든을 7→6으로 정정(손으로 재계산, `PROPOSALS.md` 기록). 명세가 닫지 않은 규칙 선택 6건은 P-M2-1. 커밋 `8efd8fe`(feat). 시작 때 주간 사용률 5%.
- 2026-11-18: M1 제안 P-M1-1~3 승인 반영. 순수성 점검을 주석 제외 패턴으로 바꾸고(`Select-String`에 `-Recurse`가 없어 원래 명령은 실행 불가였음, 명세 3개 수정), Reader 엄격성을 `DUNGEON_SCHEMA.md` §2.1 공식 규칙으로 올리고, Unity NUnit 단언 규칙을 `CLAUDE.md`에 추가. `decisions.md`에 ADR 1건. 문서만 변경, 코드와 테스트는 그대로.
- 2026-11-18: M1 던전 코어(나머지) `/goal` 완료(반복 2회, 첫 무인 루프). `DungeonReader`(엄격 읽기, 후행 쉼표/NaN 등 비표준 JSON 거부 포함), `DungeonWriter`(결정적 출력), `DungeonLoader`, `RoomGraph`, `EntityType.ItemBomb`, 링크 `OneWay`, `DungeonLimits.MaxFileBytes/MaxJsonDepth`, 샘플 24개, 테스트 121개 추가. `test-core.ps1` 178/178, `test-unity.ps1` 178/178(exit 0). 순수성 점검은 `IClock`/`IRandom`의 기존 주석 2줄만 걸림(실사용 없음, PROPOSALS P-M1-1). 커밋 `aa520c4`(docs), `63f9f51`(feat). 시작 때 주간 사용률 3%.
- 2026-11-18: 기획 세션: M1~M3 구현 명세(`docs/specs/m1-dungeon-core.md`, `m2-solver.md`, `m3-economy.md`, 모두 템플릿 §0 통과)와 `/goal` 프롬프트(`LOOPS.md`) 작성. 열린 결정 확정: 실시간 전투(솔버는 퍼즐 레이어만), Gold 성장과 일반/하드 모드와 주간 한도, 첫 던전 시간 문제 해결(생산량 2.5배, 시작 Wood 50), 오프라인 상한 24시간, 링크 자동 이동과 `oneWay`. ECONOMY/GDD/SCHEMA 갱신과 ADR 5건 추가. 문서만 변경. 커밋 대기.
- 2026-11-16: `docs/README.md`(문서 인덱스, 폴더 규칙, 워크플로우)와 `docs/specs/_TEMPLATE.md`(루프 준비 점검 포함 명세 템플릿) 작성, `CLAUDE.md` "Read first"에 README 추가. 옛 기획 세션 카드를 폐기하고 새 경로로 재제안(`task_e3d526e9`). 직전 커밋 2개가 스테이징 실수로 어긋나 푸시 전 로컬 커밋만 `reset --soft`로 되돌려 재커밋. 커밋 대기.
- 2026-11-16: 문서 구조 개편(FM 참고): `GDD.md`, `ECONOMY.md` → `docs/design/`, `DUNGEON_SCHEMA.md` → `docs/specs/`. 경로 참조 9개 파일 수정(`.claude/settings.json`의 `ECONOMY.md` 보호 규칙 포함). 옛 경로 잔존 없음, `test-core.ps1` 57/57. 커밋 `75a9f41`(docs), `84eaead`(chore).
- 2026-11-16: P2 결정 반영: 엔티티 id는 던전 전체 유일, params는 type별 규칙(`DUNGEON_SCHEMA.md` §2.1~2.3 신설). Validator에 오류 코드 3개와 `LockNames` 추가, 테스트 11개 추가. `test-core.ps1` 57/57, `test-unity.ps1` 57/57 통과. 커밋 `d88f647`(docs), `815dc47`(feat).

## Next up
- [ ] `git push` (사용자가 직접). `origin/master`는 `f9601b1`이고 이후 커밋은 푸시 전
- [ ] `docs/specs/m1-dungeon-core.md` §10 구현 커밋(`63f9f51`) 기록과 명세 상태 갱신(구현이 끝나면 `_archive/`)
- [ ] M3 경제 `/goal`(Sonnet 5.5, M2와 독립)
- [ ] M2 샘플 `steps` 골든 검토(사람이 센 값. `multi_room_boss`는 7→6 정정됨, `PROPOSALS.md` 참고)와 P-M2-1 승인/수정
- [ ] `docs/specs/m2-solver.md` §10 구현 커밋(`8efd8fe`) 기록과 명세 `_archive/` 이동

## Blocked / Open questions
- Git LFS / `.gitattributes` 미설정. 바이너리 아트가 들어오기 전에 결정 필요.
- 루프 중 5시간 한도 도달 후 자동 재개가 이 환경에서 동작하는지 미검증(FM에서는 동작했다고 함).
- GDD §9는 카메라(6번)만 남음(M4 전용). 나머지는 확정 또는 [임시]로 정리됨.
- 하루 1회 접속 방치 봇이 소비 비율 0.3을 못 채울 수 있음(M3 시뮬레이터가 판정, 범위 밖이면 `PROPOSALS.md`).
- 아직 시험하지 못한 것: 에디터 열림 검사(코드 10), `ask` 규칙과 `.meta` 편집 차단, 마감 도달, 5시간 한도 재개. 확인됨: 스킬 호출, 세션 가드, 자동 커밋, Unity 배치 테스트, 반복 사이 가드(2회).
- M1 루프 중 `RoomGraph.cs` 쓰기가 "permission request aborted"로 1회 취소됨(원인 미확인, `acceptEdits` 설정에도 발생. 세션 권한 모드가 설정과 다를 가능성). 재시도로 통과. 다음 루프 시작 전 세션 권한 모드를 확인한다.
- `docs/PROPOSALS.md` 생성됨. `docs/BLOCKED.md`, `docs/reports/`는 아직 없음

## Notes for future me
- Core 테스트는 dotnet `net10.0`에서 돈다. Core는 `LangVersion 9.0` 유지. 최종 API 호환 확인은 Unity 테스트.
- 루프 세션 상태는 `Logs/loop/session.json` (`CLAUDE.md`의 "Loop session guard" 참고).
- Unity 배치모드 테스트 결과는 `Logs/cli/unity-<Platform>-results.xml`. 에디터가 열려 있으면 `test-unity.ps1`이 코드 10으로 끝나며, 10/11/198은 "실행 못 함"이라 3연속 실패 카운트에 넣지 않는다.
- Newtonsoft 버전은 Unity 패키지(3.2.1 = 13.0.2)와 `.csproj` `Newtonsoft.Json`을 항상 같게 유지한다. Unity 패키지 버전을 올리면 번들 DLL 버전을 확인해 `.csproj`도 맞춘다.
- 링크는 끝점 칸에 들어가면 자동 이동한다(선택 행동 아님). 낙하는 바닥 칸의 `oneWay` 링크다. 후속 기믹(색깔 문, 갈고리, 수위)은 스키마, 명세, 샘플, 솔버 규칙 순서로 추가한다. 모델에 링크 `OneWay`와 `ItemBomb`이 있다(M1에서 추가). `RoomGraph`는 방향을 따르고 존재하지 않는 방 id는 `ArgumentException`.
- Core 테스트에서 컬렉션 부정 단언은 `Has.None.EqualTo`를 쓴다(`Does.Not.Contain(enum)`은 Unity NUnit에서 컴파일 안 됨). 테스트에서 샘플 텍스트를 비교할 때는 줄바꿈을 `\n`으로 정규화한다(autocrlf). 샘플은 `Assets/Tests/Core/Samples/dungeon/`, 생성 스크립트는 커밋하지 않았다(샘플 자체가 원본).
- 이 환경에서 Bash 도구로 `.ps1`을 직접 실행하면 실행 정책에 막힌다. PowerShell 도구로 `powershell -File scripts/...`를 쓴다. `test-unity.ps1`은 10분 넘게 걸릴 수 있어 백그라운드로 돌린다.
- 시작/목표/연결 위치가 벽 위인지, 연결이 문 엔티티와 맞는지 같은 의미 검증은 Validator가 아니라 솔버(M2) 범위다.
- 문서 구조: `docs/design/`(기획, 사람 소유), `docs/specs/`(구현 명세, 루프의 입력, 구현이 끝나면 `_archive/`), 운영 문서는 `docs/` 루트. 경로는 `docs/design/GDD.md`처럼 전체 경로로 적는다. `ops/` 폴더는 `BLOCKED.md`와 `reports/`가 늘면 그때 검토.
- 파일을 `git mv`한 뒤 `git add`에 옛 경로를 넣으면 명령 전체가 실패한다(`pathspec ... did not match`). 커밋 전에 `git add`의 종료 코드와 `git diff --cached --stat`로 스테이징 목록이 계획과 같은지 확인한다.
- 솔버 구조: 규칙은 `Core/Dungeon/Solver/PuzzleModel.cs` 한 곳(상태는 int[]: 방,x,y,열쇠,보스열쇠,폭탄,블록 위치,해제 비트). 새 기믹(갈고리, 색깔 문)은 스키마, 명세, 샘플, `PuzzleModel` 순서로 추가한다. 샘플 manifest는 한 줄에 객체 하나(테스트 asmdef에 Newtonsoft 참조 없음). Bash heredoc이 한글/따옴표 섞인 긴 코드에서 깨지면 Write 도구를 쓴다.
