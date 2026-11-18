# progress.md — 현재 진행 상황

> 세션 시작 때 가장 먼저 읽는다. 루프 모드에서는 매 `/goal` 종료 시 에이전트가 갱신하고, 대화 모드에서는 사용자 승인 후 갱신한다.
> 짧게 유지한다: Recently done은 최근 7개만 두고 나머지는 `docs/progress-archive.md`로 옮긴다(아카이브는 세션 시작 때 읽지 않는다). 규칙은 `end-of-day` 스킬 참고.

## Current focus
기획 세션 완료: M1·M2·M3 명세와 `/goal` 프롬프트가 `docs/specs/`, `docs/LOOPS.md`에 있다(커밋 대기). 다음은 (1) 문서 커밋, (2) M1 나머지 `/goal`을 첫 무인 루프로 실행(`docs/LOOPS.md`의 "M1 던전 코어(나머지)"), 이어서 M2(Opus 권장)와 M3.

## Recently done
- 2026-11-18: 기획 세션: M1~M3 구현 명세(`docs/specs/m1-dungeon-core.md`, `m2-solver.md`, `m3-economy.md`, 모두 템플릿 §0 통과)와 `/goal` 프롬프트(`LOOPS.md`) 작성. 열린 결정 확정: 실시간 전투(솔버는 퍼즐 레이어만), Gold 성장과 일반/하드 모드와 주간 한도, 첫 던전 시간 문제 해결(생산량 2.5배, 시작 Wood 50), 오프라인 상한 24시간, 링크 자동 이동과 `oneWay`. ECONOMY/GDD/SCHEMA 갱신과 ADR 5건 추가. 문서만 변경. 커밋 대기.
- 2026-11-16: `docs/README.md`(문서 인덱스, 폴더 규칙, 워크플로우)와 `docs/specs/_TEMPLATE.md`(루프 준비 점검 포함 명세 템플릿) 작성, `CLAUDE.md` "Read first"에 README 추가. 옛 기획 세션 카드를 폐기하고 새 경로로 재제안(`task_e3d526e9`). 직전 커밋 2개가 스테이징 실수로 어긋나 푸시 전 로컬 커밋만 `reset --soft`로 되돌려 재커밋. 커밋 대기.
- 2026-11-16: 문서 구조 개편(FM 참고): `GDD.md`, `ECONOMY.md` → `docs/design/`, `DUNGEON_SCHEMA.md` → `docs/specs/`. 경로 참조 9개 파일 수정(`.claude/settings.json`의 `ECONOMY.md` 보호 규칙 포함). 옛 경로 잔존 없음, `test-core.ps1` 57/57. 커밋 `75a9f41`(docs), `84eaead`(chore).
- 2026-11-16: P2 결정 반영: 엔티티 id는 던전 전체 유일, params는 type별 규칙(`DUNGEON_SCHEMA.md` §2.1~2.3 신설). Validator에 오류 코드 3개와 `LockNames` 추가, 테스트 11개 추가. `test-core.ps1` 57/57, `test-unity.ps1` 57/57 통과. 커밋 `d88f647`(docs), `815dc47`(feat).
- 2026-11-13: JSON 직렬화 방식을 b+(Newtonsoft 단일 스택, 던전만 엄격 매핑)로 결정하고 `decisions.md`에 기록. `com.unity.nuget.newtonsoft-json` 3.2.1 추가(`manifest.json`, `DBV.Core.asmdef`, `.csproj`), dotnet 쪽은 Unity 번들에 맞춰 13.0.2. 적용 후 `test-core.ps1` 46/46, `test-unity.ps1` 46/46 통과. 커밋 `b832b8e`(docs), `f9601b1`(config).
- 2026-11-13: 시범 루프(반복 1회): 던전 모델/Validator 구현(`Assets/Scripts/Core/Dungeon`), 테스트 39개 추가. `test-core.ps1` 46/46 통과, `test-unity.ps1` EditMode 46/46 통과(exit 0). 커밋 c02ab95. 시작 때 가드: 주간 32%. 샘플 오류 1건을 샘플 쪽 수정으로 해결(검증기 불변).
- 2026-11-13: M0 하네스 검증 완료. `test-core.ps1`은 .NET 8 런타임 부재로 실패해 csproj를 `net10.0`으로 변경 후 7개 통과. `test-unity.ps1`도 EditMode 7개 통과(`Exiting with code 0 (Ok)`), `DBV.Core`/`DBV.Core.Tests` asmdef 컴파일 확인.

## Next up
- [ ] `git push` (사용자가 직접). `origin/master`는 `f9601b1`이고 이후 커밋은 푸시 전
- [ ] 문서 커밋 후 M1 나머지 `/goal` 실행(시작 전: Unity Editor 닫기, `git status` 깨끗한지 확인)
- [ ] M1 완료 후 M2(Opus 권장), M3(Sonnet) `/goal`. 둘은 서로 독립
- [ ] M2 샘플의 `steps` 골든 값은 사람이 센 값이라 첫 실행 뒤 점검

## Blocked / Open questions
- Git LFS / `.gitattributes` 미설정. 바이너리 아트가 들어오기 전에 결정 필요.
- 루프 중 5시간 한도 도달 후 자동 재개가 이 환경에서 동작하는지 미검증(FM에서는 동작했다고 함).
- GDD §9는 카메라(6번)만 남음(M4 전용). 나머지는 확정 또는 [임시]로 정리됨.
- 하루 1회 접속 방치 봇이 소비 비율 0.3을 못 채울 수 있음(M3 시뮬레이터가 판정, 범위 밖이면 `PROPOSALS.md`).
- 아직 시험하지 못한 것: 에디터 열림 검사(코드 10), `ask` 규칙과 `.meta` 편집 차단, 무인 루프 자체(시범 루프는 반복 1회에 사용자가 입회했으므로 마감 도달, 반복 사이 가드, 무인 권한 정지는 미검증). 시범 루프에서 확인됨: 스킬 호출, 세션 가드, 자동 커밋, Unity 배치 테스트
- `docs/PROPOSALS.md` 생성됨. `docs/BLOCKED.md`, `docs/reports/`는 아직 없음

## Notes for future me
- Core 테스트는 dotnet `net10.0`에서 돈다. Core는 `LangVersion 9.0` 유지. 최종 API 호환 확인은 Unity 테스트.
- 루프 세션 상태는 `Logs/loop/session.json` (`CLAUDE.md`의 "Loop session guard" 참고).
- Unity 배치모드 테스트 결과는 `Logs/cli/unity-<Platform>-results.xml`. 에디터가 열려 있으면 `test-unity.ps1`이 코드 10으로 끝나며, 10/11/198은 "실행 못 함"이라 3연속 실패 카운트에 넣지 않는다.
- Newtonsoft 버전은 Unity 패키지(3.2.1 = 13.0.2)와 `.csproj` `Newtonsoft.Json`을 항상 같게 유지한다. Unity 패키지 버전을 올리면 번들 DLL 버전을 확인해 `.csproj`도 맞춘다.
- 링크는 끝점 칸에 들어가면 자동 이동한다(선택 행동 아님). 낙하는 바닥 칸의 `oneWay` 링크다. 후속 기믹(색깔 문, 갈고리, 수위)은 스키마, 명세, 샘플, 솔버 규칙 순서로 추가한다. 기존 모델에는 링크 `OneWay`와 `ItemBomb`이 아직 없다(M1 루프가 추가).
- 시작/목표/연결 위치가 벽 위인지, 연결이 문 엔티티와 맞는지 같은 의미 검증은 Validator가 아니라 솔버(M2) 범위다.
- 문서 구조: `docs/design/`(기획, 사람 소유), `docs/specs/`(구현 명세, 루프의 입력, 구현이 끝나면 `_archive/`), 운영 문서는 `docs/` 루트. 경로는 `docs/design/GDD.md`처럼 전체 경로로 적는다. `ops/` 폴더는 `BLOCKED.md`와 `reports/`가 늘면 그때 검토.
- 파일을 `git mv`한 뒤 `git add`에 옛 경로를 넣으면 명령 전체가 실패한다(`pathspec ... did not match`). 커밋 전에 `git add`의 종료 코드와 `git diff --cached --stat`로 스테이징 목록이 계획과 같은지 확인한다.
