# progress.md — 현재 진행 상황

> 세션 시작 때 가장 먼저 읽는다. 루프 모드에서는 매 `/goal` 종료 시 에이전트가 갱신하고, 대화 모드에서는 사용자 승인 후 갱신한다.
> 짧게 유지한다: Recently done은 최근 7개만 두고 나머지는 `docs/progress-archive.md`로 옮긴다(아카이브는 세션 시작 때 읽지 않는다). 규칙은 `end-of-day` 스킬 참고.

## Current focus
시범 루프로 던전 모델/Validator 완료. 사람이 루프 장치 동작(종료 보고, 권한 멈춤)을 점검한 뒤 M1 나머지(JSON 직렬화, 방 그래프)로 넘어간다. 직렬화 라이브러리 선택은 `docs/PROPOSALS.md` P1.

## Recently done
- 2026-11-13: 시범 루프(반복 1회): 던전 모델/Validator 구현(`Assets/Scripts/Core/Dungeon`), 테스트 39개 추가. `test-core.ps1` 46/46 통과, `test-unity.ps1` EditMode 46/46 통과(exit 0). 커밋 c02ab95. 시작 때 가드: 주간 32%. 샘플 오류 1건을 샘플 쪽 수정으로 해결(검증기 불변).
- 2026-11-13: M0 하네스 검증 완료. `test-core.ps1`은 .NET 8 런타임 부재로 실패해 csproj를 `net10.0`으로 변경 후 7개 통과. `test-unity.ps1`도 EditMode 7개 통과(`Exiting with code 0 (Ok)`), `DBV.Core`/`DBV.Core.Tests` asmdef 컴파일 확인.
- 2026-11-13: `test-unity.ps1` 보강(이 프로젝트 에디터가 열려 있으면 코드 10으로 종료, 실패 테스트 출력, 198 안내, `Logs/cli/` 출력, 영어 메시지). 실제 실행 통과. 에디터 열림 검사는 미시험.
- 2026-11-13: 작업 규칙 정립(FM 참고). CLAUDE.md를 영어로 재작성: 루프/대화 모드 분리, 루프 세션 가드(마감 05:00, 주간 70% 중단, 재개), 루프 모델 선택(기본 Sonnet, 조건부 승격).
- 2026-11-13: 도구 이식: 스킬 `git-commit`, `systematic-debugging`, `end-of-day`(대화/루프 두 모드), 에이전트 `unity-csharp-reviewer`. `.claude/settings.json` 권한 규칙 적용(`git push` 차단 확인).
- 2026-11-13: `docs/decisions.md` 생성(결정 5건). `PROPOSALS.md`는 미결정 제안, `decisions.md`는 결정 완료 기록. `docs/LOOPS.md`에 `end-of-day` 연결.
- 2026-11-13: git 저장소 초기화, 원격 `origin` = `..._Unity_LoopEngineering.git` 연결(빈 저장소 확인).

## Next up
- [ ] `git push -u origin master` (사용자가 직접)
- [ ] 사람 결정: `docs/PROPOSALS.md` P1(직렬화 라이브러리), P2(스키마 문서와 차이)
- [ ] M1 던전 코어 (`docs/LOOPS.md`의 M1 `/goal`)

## Blocked / Open questions
- Git LFS / `.gitattributes` 미설정. 바이너리 아트가 들어오기 전에 결정 필요.
- 루프 중 5시간 한도 도달 후 자동 재개가 이 환경에서 동작하는지 미검증(FM에서는 동작했다고 함).
- GDD §9 미결정 사항 1~7은 사람이 정해야 함(카메라, 전투 방식 등).
- 아직 시험하지 못한 것: 에디터 열림 검사(코드 10), `ask` 규칙과 `.meta` 편집 차단, 5시간 한도 자동 재개. 시범 루프에서 확인됨: 스킬 호출, 세션 가드, 자동 커밋, Unity 배치 테스트
- `docs/PROPOSALS.md` 생성됨. `docs/BLOCKED.md`, `docs/reports/`는 아직 없음

## Notes for future me
- Core 테스트는 dotnet `net10.0`에서 돈다. Core는 `LangVersion 9.0` 유지. 최종 API 호환 확인은 Unity 테스트.
- 루프 세션 상태는 `Logs/loop/session.json` (`CLAUDE.md`의 "Loop session guard" 참고).
- Unity 배치모드 테스트 결과는 `Logs/cli/unity-<Platform>-results.xml`. 에디터가 열려 있으면 `test-unity.ps1`이 코드 10으로 끝나며, 10/11/198은 "실행 못 함"이라 3연속 실패 카운트에 넣지 않는다.
