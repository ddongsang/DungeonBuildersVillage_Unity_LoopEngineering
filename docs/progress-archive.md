# progress-archive.md — 오래된 진행 기록 (세션 시작 때 읽지 않는다)

- 2026-11-13: 첫 커밋 6개(Unity 프로젝트 / 기본 문서 / 작업 규칙 문서 / DBV.Core / 하네스 / Claude 환경)로 나눠 커밋. **push는 아직 안 함**(사용자가 직접).
- 2026-11-13: git 저장소 초기화, 원격 `origin` = `..._Unity_LoopEngineering.git` 연결(빈 저장소 확인).
- 2026-11-13: 작업 규칙 정립(FM 참고). CLAUDE.md를 영어로 재작성: 루프/대화 모드 분리, 루프 세션 가드(마감 05:00, 주간 70% 중단, 재개), 루프 모델 선택(기본 Sonnet, 조건부 승격).
- 2026-11-13: `docs/decisions.md` 생성(결정 5건). `PROPOSALS.md`는 미결정 제안, `decisions.md`는 결정 완료 기록. `docs/LOOPS.md`에 `end-of-day` 연결.
- 2026-11-13: 도구 이식: 스킬 `git-commit`, `systematic-debugging`, `end-of-day`(대화/루프 두 모드), 에이전트 `unity-csharp-reviewer`. `.claude/settings.json` 권한 규칙 적용(`git push` 차단 확인).
- 2026-11-13: `test-unity.ps1` 보강(이 프로젝트 에디터가 열려 있으면 코드 10으로 종료, 실패 테스트 출력, 198 안내, `Logs/cli/` 출력, 영어 메시지). 실제 실행 통과. 에디터 열림 검사는 미시험.
- 2026-11-13: M0 하네스 검증 완료. `test-core.ps1`은 .NET 8 런타임 부재로 실패해 csproj를 `net10.0`으로 변경 후 7개 통과. `test-unity.ps1`도 EditMode 7개 통과(`Exiting with code 0 (Ok)`), `DBV.Core`/`DBV.Core.Tests` asmdef 컴파일 확인.
