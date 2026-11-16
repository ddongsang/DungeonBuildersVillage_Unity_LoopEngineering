# decisions.md — 결정 기록 (ADR-lite)

> "왜 X 대신 Y를 골랐나"를 남긴다. **결정이 끝난 것만** 적는다.
> - 미결정 제안(허용 범위 변경, 패키지 추가 등)은 `docs/PROPOSALS.md`에 쓰고, 사람이 승인하면 여기로 옮긴다.
> - 최신 항목이 위. 한 항목은 아래 형식을 짧게 유지한다. 세부 규칙 본문은 CLAUDE.md에 있다.
> - 에이전트는 사람의 결정이 없는 사항을 이 파일에 쓰지 않는다(루프 모드에서는 `PROPOSALS.md`).

```
## YYYY-MM-DD: 제목
**Context**: 
**Decision**: 
**Alternatives considered**: 
**Why this**: 
**Trade-offs accepted**: 
```

---

## 2026-11-16: 문서를 design/ 과 specs/ 로 나누고 운영 문서는 docs/ 루트에 둔다
**Context**: `docs/`에 기획, 구현 기준, 운영 기록이 평평하게 섞여 읽기 어려웠다. 무인 루프(`/goal`)는 "판정 가능한 완료 조건이 있는 구현 명세"를 입력으로 받아야 하는데, 지금은 완료 조건이 GDD §8 표 안에 기획 내용과 섞여 있다.
**Decision**: FM 구조를 참고해 `docs/design/`(기획, 사람 소유: `GDD.md`, `ECONOMY.md`)과 `docs/specs/`(구현 명세: `DUNGEON_SCHEMA.md`, 앞으로 마일스톤별 명세, 구현이 끝나면 `_archive/`)로 나눈다. `progress.md`, `decisions.md`, `LOOPS.md`, `PROPOSALS.md` 같은 운영 문서는 `docs/` 루트에 둔다. 명세 템플릿에는 범위(포함/제외), 기준 문서, 명령 출력으로 판정되는 완료 조건, 검증 데이터, Open Questions를 넣어 루프 준비 조건을 문서 구조로 만든다. 파일 이름은 바꾸지 않고 경로 참조만 수정했다.
**Alternatives considered**: 운영 문서를 `ops/`로 분리(지금은 5개뿐이라 이득보다 경로 변경 비용이 커서 보류, `BLOCKED.md`와 `reports/`가 늘면 재검토). 파일 이름을 FM식 소문자 kebab-case로 변경(변경만 늘어서 제외). 구조를 그대로 두고 인덱스만 추가.
**Why this**: 경로만 보고 "사람이 정하는 것 / 구현 기준 / 작업 기록"을 구분할 수 있고, `/goal`이 명세 하나를 기준으로 쓰이게 된다. 루트의 `progress.md`와 `decisions.md`는 세션 시작 때 읽는 파일이라 경로가 바뀌지 않아 스킬과 지침 수정이 줄었다.
**Trade-offs accepted**: 경로 참조를 한 번 고쳐야 했고(9개 파일), `.claude/settings.json`의 `ECONOMY.md` 보호 규칙 경로를 놓치면 보호가 조용히 풀리는 위험이 있어 grep으로 잔존 경로가 없음을 확인했다. 파일 이름만 쓴 본문 표기는 그대로 두었다.

## 2026-11-16: 엔티티 id는 던전 전체 유일, params는 type별 허용 필드를 닫힌 규칙으로 검증
**Context**: 스키마가 엔티티 id의 유일 범위와 params 내용을 정하지 않았다. 스위치는 다른 방의 엔티티를 가리킬 수 있어야 하고, 잘못된 params가 구조 검증을 통과하면 솔버(M2)가 데이터를 믿을 수 없다.
**Decision**: 엔티티 id는 던전 전체에서 유일하다. `door_locked`는 `lock`(`key_small` 또는 `key_boss`)이 필수, `switch`는 `targets`가 1개 이상이고 대상은 `door_switch`만 가능, 그 외 type은 params를 가질 수 없다. 규칙은 `DUNGEON_SCHEMA.md` §2.3에 명시하고 Validator와 테스트로 보호한다.
**Alternatives considered**: 엔티티 id를 방 안에서만 유일(다른 방 참조에 '방id.엔티티id' 주소 형식이 필요). params 검증을 lock 값만 하거나 M2로 미룸(솔버가 잘못된 params를 따로 걸러야 함).
**Why this**: 참조가 모호하지 않고, 솔버가 "params는 믿을 수 있다"는 전제로 설계된다. 규칙이 단순해 지금 확정해도 비용이 작다.
**Trade-offs accepted**: 스위치와 연동되는 블록 type이 생기면 허용 대상 목록을 고치고 테스트를 추가해야 한다.

## 2026-11-13: JSON은 Newtonsoft 하나로 쓰고, 던전만 엄격 매핑 계층을 둔다 (b+)
**Context**: JSON 용도가 셋이다: 신뢰하지 않는 던전 파일(M1, M6), 로컬 저장(M3 이후), 서버 통신 DTO(M7). Core는 UnityEngine 참조 금지라 `JsonUtility`를 쓸 수 없다. 던전 입력은 모르는 필드/type 거부, 깊이/크기 제한, 형 변환 금지가 필요하다.
**Decision**: `com.unity.nuget.newtonsoft-json` 3.2.1을 Core의 단일 JSON 스택으로 쓴다(dotnet 테스트는 `Newtonsoft.Json` 13.0.2로 Unity 번들과 맞춤). 저장과 서버 DTO는 자동 바인딩, 던전은 `JToken` 트리로 파싱한 뒤(`MaxDepth`, `DateParseHandling.None`, 길이 사전 검사) 직접 짠 엄격 매핑으로 `DungeonData`를 만든다. `DungeonData`는 JSON 라이브러리를 모른다.
**Alternatives considered**: (a) System.Text.Json: Unity 6 기본 포함이 아니고 AOT 위험. (c) Core 안에 파서와 writer 직접 구현: 의존성은 없지만 저장/DTO가 늘수록 손 매핑과 숫자/이스케이프 버그 위험이 커진다.
**Why this**: 직접 짜야 하는 부분(엄격 매핑)만 직접 짜고 토크나이저와 writer는 검증된 라이브러리에 맡긴다. 매핑 계층이 라이브러리를 숨겨서 나중에 교체해도 피해가 작다.
**Trade-offs accepted**: 패키지 의존성 추가(Unity와 NuGet 버전을 수동으로 맞춰야 함). 저장/DTO 쪽은 IL2CPP/AOT 제약이 생길 수 있다. 서버 스택이 JSON이 아니면 그때 다시 본다(M7).

## 2026-11-13: 마무리 절차를 `end-of-day` 스킬 하나로 두고 대화/루프 두 모드로 나눔
**Context**: FM의 `end-of-day`는 사람이 단계마다 확인하는 방식이라 무인 루프와 맞지 않는다. 루프는 이전 컨텍스트 없이 시작하므로 `progress.md`가 최신이어야 한다.
**Decision**: 스킬 하나에 두 갈래를 둔다. 대화 모드는 승인 후 갱신하고 `git-commit`으로 인계한다. 루프 모드는 승인 없이 `progress.md`를 갱신하고, 선택 사항과 문서 어긋남은 `PROPOSALS.md`에 기록하며(`decisions.md`와 GDD/ECONOMY/SCHEMA는 쓰지 않음), 테스트 통과 시 `docs:` 커밋을 한다. 루프는 완료, 마감, 주간 한도, 막힘 어느 경우에도 종료 전에 이 절차를 실행한다. 읽기 전용 루프(야간 회귀)는 제외한다.
**Alternatives considered**: 대화용과 루프용 스킬을 따로 둠. 루프에서는 `progress.md`를 갱신하지 않음.
**Why this**: 절차가 한 곳에 있어야 두 모드가 어긋나지 않는다.
**Trade-offs accepted**: 에이전트가 규칙을 따르는 방식이라 강제력이 없다. 한도에 막혀 갑자기 끊기면 갱신이 빠질 수 있어서 종료 보고에 갱신 여부를 적게 했다.

## 2026-11-13: `test-unity.ps1`은 이 프로젝트의 에디터만 막는다
**Context**: CLAUDE.md는 FM 규칙대로 "에디터가 하나라도 열려 있으면 실행 금지"였는데, FM 에디터를 자주 열어 두는 환경에서 불필요하게 막힌다.
**Decision**: 경로가 `\Editor\Unity.exe`인 프로세스 중 명령줄에 이 프로젝트 경로가 있거나 명령줄을 읽을 수 없는 것만 막고 종료 코드 10("실행 못 함")을 낸다. 10, 11, 198은 테스트 실패가 아니므로 "같은 실패 3연속" 카운트에 넣지 않는다.
**Alternatives considered**: 에디터가 하나라도 있으면 막기. 검사 없이 Unity에 맡기기(프로젝트 잠금 오류로 끝나 원인을 알기 어려움).
**Why this**: 실제로 충돌하는 경우만 막으면서 원인이 분명한 메시지를 준다.
**Trade-offs accepted**: 명령줄에 경로가 없는 방식으로 열린 에디터는 놓칠 수 있고, 이 검사는 아직 실제 에디터로 시험하지 못했다.

## 2026-11-13: 권한 설정으로 위험 작업을 도구 수준에서 차단
**Context**: push 금지 등이 CLAUDE.md 문장으로만 존재하면 무인 루프에서 강제력이 없다. 반대로 허용 목록이 없으면 루프가 승인 요청에서 멈춘다.
**Decision**: `.claude/settings.json`에 allow(테스트, 커밋 준비, 시각/에디터 감지), ask(ECONOMY, scripts, csproj, asmdef, 패키지, 프로젝트 설정, `.claude/`), deny(push, `reset --hard`, rebase, tag, 브랜치 강제 삭제, clean, `Library/` `Temp/` `UserSettings/` `.meta` 편집)를 둔다. `git push --dry-run`이 차단되는 것까지 확인했다.
**Alternatives considered**: CLAUDE.md 문장만 사용. PreToolUse 훅으로 명령 문자열 전체 검사.
**Why this**: 설정이 가장 적은 비용으로 강제력을 준다. 검증기 보호 파일은 `ask`라서 대화에서는 확인을 받고, 루프에서는 답할 사람이 없어 그 작업이 멈추므로 몰래 고치지 못한다.
**Trade-offs accepted**: 패턴 매칭이라 명령을 감싸면 우회될 수 있다(`git -c x=y push`, `cmd /c git push`). 시범 루프에서 새는 곳이 확인되면 PreToolUse 훅을 추가한다. `ask`/`.meta` 차단 동작은 아직 시험하지 않았다.

## 2026-11-13: 루프 기본 모델은 Sonnet 5.5, 승격은 조건부
**Context**: FM은 메인 세션이 Opus 5.5였지만 그 작업은 대화형 설계였다. 루프는 반복이 많고 주간 한도를 FM과 나눠 쓴다.
**Decision**: 루프 기본 모델은 Sonnet 5.5. `/goal` 시작 때 사용자가 모델을 정한다(판단이 많은 작업은 처음부터 Opus). 루프 중 에이전트의 승격은 서브에이전트 `model` 오버라이드로만, 조건 (a) 결정성/정확성 핵심 (b) 참고 패턴 없는 새 설계 (c) 같은 실패 2회 중 하나일 때. 주간 사용량 50% 미만은 전체 조건, 50~70%는 (a)만, 70% 이상은 중단. `/goal`당 최대 3회, 기록 필수. 마일스톤별 모델은 미리 배정하지 않는다(GDD가 아직 `[임시]`).
**Alternatives considered**: 기본 Opus. 승격 전면 금지. 50%에서 일괄 승격 금지.
**Why this**: 센서(`test-core.ps1`)가 매 반복을 검증하므로 싼 모델로 반복하는 구조가 효율적이다. 일괄 금지는 Opus가 필요한 작업을 Sonnet이 틀리게 해 재작업 비용을 만들 수 있어, 구간별로 허용 범위만 좁혔다.
**Trade-offs accepted**: 약한 모델이 테스트를 속일 가능성은 측정하지 못했다. 검증기 무결성 규칙과 리뷰어의 [HIGH] 검사로 대응하고, 징후가 보이면 해당 `/goal`만 Opus로 바꾼다. 50%, 3회는 제안값이라 조정될 수 있다.

## 2026-11-13: 루프 세션 가드 (마감 시각, 주간 한도, 재개)
**Context**: 루프가 밤새 돌 때 시간과 토큰을 통제해야 하고, FM 작업과 계정 한도를 공유한다.
**Decision**: 마감은 기본적으로 지시 이후 첫 05:00(PC 로컬 시간)이고, `/goal` 프롬프트가 마감을 직접 지정하면 그 값을 쓴다(사용자의 결정이므로 에이전트의 임의 연장 금지 규칙과 충돌하지 않음). 루프는 마감이 아니라 완료 조건 충족으로 끝나는 것이 정상이며, 마감/반복 상한/주간 한도는 안전장치다. 종료 보고에는 조건별 충족 여부와 명령 출력 근거를 적는다. 상태는 `Logs/loop/session.json`에 기록하고 매 반복 시작과 재개 직후에 가드 검사(마감, `Weekly · all models` 70% 이상이면 중단, 사용량을 못 읽으면 안전하게 중단). 마감/주간/막힘/완료로 멈춘 작업은 사용자의 재지시로만 재개. 5시간 한도는 중단 사유가 아니라 일시 정지이고, 재개되면 가드 검사부터 한다.
**Alternatives considered**: 달력상 다음 날 05:00(새벽 지시 시 27시간). 5시간 한도 90%에서 선제 정지 후 재개 예약.
**Why this**: 지시 이후 가장 가까운 05:00이 의도(밤샘 후 아침 확인)에 가장 자연스럽다. 한도 후 재개는 FM에서 자동으로 동작했다는 사용자 경험을 근거로 선제 정지를 넣지 않았다.
**Trade-offs accepted**: 가드는 에이전트가 CLAUDE.md를 따르는 방식이라 강제력이 없다(훅으로 보강 가능). 한도 후 자동 재개는 이 프로젝트에서 아직 검증하지 않았다. 반복 도중에는 끊을 수 없어 마감 후 진행 중인 반복만 마무리한다.

## 2026-11-13: 루프 모드와 대화 모드를 분리, 커밋 정책
**Context**: FM 규칙(단계마다 사람 확인, 커밋은 승인 후)을 그대로 쓰면 무인 루프가 매번 멈춘다.
**Decision**: 루프 모드는 질문 없이 파일(`BLOCKED`/`PROPOSALS`/`ASSET_REQUESTS`)로 남기고, `test-core.ps1` 통과 시 작은 단위로 자동 커밋한다. 대화 모드는 단계마다 확인하고 `git-commit` 스킬로 메시지 승인을 받아 커밋한다. push는 모든 모드에서 금지이며 제안하지도 않는다. 문서는 별도 `docs:` 커밋으로 먼저 커밋한다. CLAUDE.md는 영어, 문서/코드 주석/커밋 본문은 한국어 허용.
**Alternatives considered**: 항상 승인 후 커밋. 루프는 커밋 없이 작업 트리만 변경.
**Why this**: 센서가 통과한 작은 단위 커밋은 되돌리기 쉽고, 아침에 diff를 보고 판단할 수 있다.
**Trade-offs accepted**: 루프가 잘못된 방향의 커밋을 여러 개 만들 수 있다. 상한(20회, 같은 실패 3연속 중단)과 리뷰어, 사람의 아침 점검으로 제한한다.

## 2026-11-13: 코어 테스트 하네스를 net10.0으로 변경
**Context**: csproj가 `net8.0`이었지만 개발 PC에는 .NET 10 런타임만 있어 testhost가 실행되지 않았다(`test-core.ps1` 실패).
**Decision**: `Tools/CoreTests/DBV.Core.Tests.csproj`의 `TargetFramework`를 `net10.0`으로 바꾼다. `LangVersion 9.0`은 유지한다. 변경 후 7개 테스트 통과.
**Alternatives considered**: .NET 8 런타임 설치. `DOTNET_ROLLFORWARD=Major`(시험했으나 testhost에 적용되지 않음).
**Why this**: 한 줄 수정이고 추가 설치가 필요 없다. 8은 필수 요구가 아니라 가정이었다(csproj 주석).
**Trade-offs accepted**: net10에서는 통과하지만 Unity(C# 9, .NET Standard 2.1 계열)에서는 안 되는 API를 실수로 쓸 수 있다. `LangVersion 9.0`이 문법은 막지만 API는 못 막으므로 Unity 테스트(`test-unity.ps1`)가 마지막 방어선이다.
