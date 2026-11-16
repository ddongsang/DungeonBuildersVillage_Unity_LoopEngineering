# 문서 인덱스

## 어떤 작업에 무엇을 읽을지
| 작업 | 먼저 읽을 문서 |
|---|---|
| 게임 방향성, 마일스톤 | `design/GDD.md` |
| 자원, 비용, 유지비, 허용 범위 | `design/ECONOMY.md` |
| 던전 데이터 형식, 검증 규칙, 솔버 상태 모델 | `specs/DUNGEON_SCHEMA.md` |
| 무언가를 구현하기 직전 | `specs/{name}.md` (없으면 템플릿으로 먼저 작성) |
| 루프(`/goal`) 운영 규칙과 프롬프트 | `LOOPS.md` |
| "지금 어디까지 했지?" | `progress.md` (세션 시작 때 읽음) |
| "왜 X로 결정했지?" | `decisions.md` |
| 루프가 사람에게 남긴 제안/막힘 | `PROPOSALS.md`, `BLOCKED.md`(생기면) |

## 폴더 규칙
- `design/` — 기획. 무엇을, 왜. **사람이 소유**한다. 에이전트는 초안을 보여주고 승인받은 뒤에만 고친다.
- `specs/` — 구현 명세. 구현과 검증의 기준이며 **루프의 입력**이다. 구현이 끝나면 `specs/_archive/`로 옮긴다. 새 명세는 `specs/_TEMPLATE.md`를 복사해 쓴다.
- 루트 — 운영 문서(`progress.md`, `progress-archive.md`, `decisions.md`, `LOOPS.md`, `PROPOSALS.md`). 세션 시작 때 `progress.md`만 읽고, `progress-archive.md`는 필요할 때만 연다.

## 문서 소유권과 갱신 빈도
- `design/*` — 사람이 소유. 기획이 바뀔 때만 수정한다. `ECONOMY.md`의 허용 범위 수치는 에이전트가 수정하지 않는다(제안만).
- `specs/*` — 구현 직전에 작성하고 구현이 끝나면 보관한다. 열린 질문(Open Questions)이 비어야 루프에 넘긴다.
- `decisions.md` — 추가 전용 로그. 결정이 난 것만 적는다(항목 삭제 금지).
- `progress.md` — 매 세션과 매 루프 종료 때 갱신한다.

## 워크플로우: 아이디어에서 루프까지
1. **대화**: 토론하고 결정한다. 결정은 `design/`에 반영하고 중요한 것은 `decisions.md`에 ADR-lite로 남긴다.
2. **명세 작성**: 구현할 단위(보통 마일스톤 하나)를 `specs/{name}.md`로 쓴다. 템플릿의 "루프 준비 점검"이 모두 채워져야 한다.
3. **루프 실행**: `/goal`이 명세를 기준으로 구현하고 `test-core.ps1`로 검증한다(`LOOPS.md`).
4. **아침 점검**: 종료 보고, `PROPOSALS.md`, `BLOCKED.md`를 확인하고 사람이 결정한다.
5. **보관과 기록**: 구현이 끝난 명세는 `_archive/`로 옮기고, `end-of-day`로 `progress.md`를 갱신하고, `git-commit`으로 커밋한다.
