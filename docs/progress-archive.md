# progress-archive.md — 오래된 진행 기록 (세션 시작 때 읽지 않는다)

- 2026-11-13: 첫 커밋 6개(Unity 프로젝트 / 기본 문서 / 작업 규칙 문서 / DBV.Core / 하네스 / Claude 환경)로 나눠 커밋. **push는 아직 안 함**(사용자가 직접).
- 2026-11-13: git 저장소 초기화, 원격 `origin` = `..._Unity_LoopEngineering.git` 연결(빈 저장소 확인).
- 2026-11-13: 작업 규칙 정립(FM 참고). CLAUDE.md를 영어로 재작성: 루프/대화 모드 분리, 루프 세션 가드(마감 05:00, 주간 70% 중단, 재개), 루프 모델 선택(기본 Sonnet, 조건부 승격).
- 2026-11-13: `docs/decisions.md` 생성(결정 5건). `PROPOSALS.md`는 미결정 제안, `decisions.md`는 결정 완료 기록. `docs/LOOPS.md`에 `end-of-day` 연결.
- 2026-11-13: 도구 이식: 스킬 `git-commit`, `systematic-debugging`, `end-of-day`(대화/루프 두 모드), 에이전트 `unity-csharp-reviewer`. `.claude/settings.json` 권한 규칙 적용(`git push` 차단 확인).
- 2026-11-13: `test-unity.ps1` 보강(이 프로젝트 에디터가 열려 있으면 코드 10으로 종료, 실패 테스트 출력, 198 안내, `Logs/cli/` 출력, 영어 메시지). 실제 실행 통과. 에디터 열림 검사는 미시험.
- 2026-11-13: M0 하네스 검증 완료. `test-core.ps1`은 .NET 8 런타임 부재로 실패해 csproj를 `net10.0`으로 변경 후 7개 통과. `test-unity.ps1`도 EditMode 7개 통과(`Exiting with code 0 (Ok)`), `DBV.Core`/`DBV.Core.Tests` asmdef 컴파일 확인.
- 2026-11-13: 시범 루프(반복 1회): 던전 모델/Validator 구현(`Assets/Scripts/Core/Dungeon`), 테스트 39개 추가. `test-core.ps1` 46/46 통과, `test-unity.ps1` EditMode 46/46 통과(exit 0). 커밋 c02ab95. 시작 때 가드: 주간 32%. 샘플 오류 1건을 샘플 쪽 수정으로 해결(검증기 불변).
- 2026-11-13: JSON 직렬화 방식을 b+(Newtonsoft 단일 스택, 던전만 엄격 매핑)로 결정하고 `decisions.md`에 기록. `com.unity.nuget.newtonsoft-json` 3.2.1 추가(`manifest.json`, `DBV.Core.asmdef`, `.csproj`), dotnet 쪽은 Unity 번들에 맞춰 13.0.2. 적용 후 `test-core.ps1` 46/46, `test-unity.ps1` 46/46 통과. 커밋 `b832b8e`(docs), `f9601b1`(config).
- 2026-11-16: P2 결정 반영: 엔티티 id는 던전 전체 유일, params는 type별 규칙(`DUNGEON_SCHEMA.md` §2.1~2.3 신설). Validator에 오류 코드 3개와 `LockNames` 추가, 테스트 11개 추가. `test-core.ps1` 57/57, `test-unity.ps1` 57/57 통과. 커밋 `d88f647`(docs), `815dc47`(feat).
- 2026-11-16: 문서 구조 개편(FM 참고): `GDD.md`, `ECONOMY.md` → `docs/design/`, `DUNGEON_SCHEMA.md` → `docs/specs/`. 경로 참조 9개 파일 수정(`.claude/settings.json`의 `ECONOMY.md` 보호 규칙 포함). 옛 경로 잔존 없음, `test-core.ps1` 57/57. 커밋 `75a9f41`(docs), `84eaead`(chore).
- 2026-11-16: `docs/README.md`(문서 인덱스, 폴더 규칙, 워크플로우)와 `docs/specs/_TEMPLATE.md`(루프 준비 점검 포함 명세 템플릿) 작성, `CLAUDE.md` "Read first"에 README 추가. 옛 기획 세션 카드를 폐기하고 새 경로로 재제안(`task_e3d526e9`). 직전 커밋 2개가 스테이징 실수로 어긋나 푸시 전 로컬 커밋만 `reset --soft`로 되돌려 재커밋. 커밋 대기.
- 2026-11-18: 기획 세션: M1~M3 구현 명세(`docs/specs/m1-dungeon-core.md`, `m2-solver.md`, `m3-economy.md`, 모두 템플릿 §0 통과)와 `/goal` 프롬프트(`LOOPS.md`) 작성. 열린 결정 확정: 실시간 전투(솔버는 퍼즐 레이어만), Gold 성장과 일반/하드 모드와 주간 한도, 첫 던전 시간 문제 해결(생산량 2.5배, 시작 Wood 50), 오프라인 상한 24시간, 링크 자동 이동과 `oneWay`. ECONOMY/GDD/SCHEMA 갱신과 ADR 5건 추가. 문서만 변경. 커밋 대기.
- 2026-11-18: M1 던전 코어(나머지) `/goal` 완료(반복 2회, 첫 무인 루프). `DungeonReader`(엄격 읽기, 후행 쉼표/NaN 등 비표준 JSON 거부 포함), `DungeonWriter`(결정적 출력), `DungeonLoader`, `RoomGraph`, `EntityType.ItemBomb`, 링크 `OneWay`, `DungeonLimits.MaxFileBytes/MaxJsonDepth`, 샘플 24개, 테스트 121개 추가. `test-core.ps1` 178/178, `test-unity.ps1` 178/178(exit 0). 순수성 점검은 `IClock`/`IRandom`의 기존 주석 2줄만 걸림(실사용 없음, PROPOSALS P-M1-1). 커밋 `aa520c4`(docs), `63f9f51`(feat). 시작 때 주간 사용률 3%.
- 2026-11-18: M1 제안 P-M1-1~3 승인 반영. 순수성 점검을 주석 제외 패턴으로 바꾸고(`Select-String`에 `-Recurse`가 없어 원래 명령은 실행 불가였음, 명세 3개 수정), Reader 엄격성을 `DUNGEON_SCHEMA.md` §2.1 공식 규칙으로 올리고, Unity NUnit 단언 규칙을 `CLAUDE.md`에 추가. `decisions.md`에 ADR 1건. 문서만 변경, 코드와 테스트는 그대로.
