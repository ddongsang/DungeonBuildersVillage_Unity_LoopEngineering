# PROPOSALS — 사람이 결정할 제안 (미결정)

> 루프가 혼자 정하면 안 되는 선택과 문서/코드 어긋남을 적는다. 승인되면 `docs/decisions.md`로 옮긴다.

## 2026-11-13 시범 루프

### P2. DUNGEON_SCHEMA.md §2와 구현의 차이
- 파일 크기 ≤ 256 KB는 직렬화 단계에서 검사해야 해서 Validator에 넣지 않았다(DungeonLimits에 주석으로 남김). 문서를 "직렬화 단계 규칙"으로 구분해 주면 좋다.
- 문서에 없는데 추가한 오류 코드: UnsupportedSchemaVersion, EmptyId, UnknownTile, UnknownEntityType, InvalidRoomSize, NullField. 모두 §2의 "거부" 취지에 맞춘 것이다. 문서에 반영할지 확인 필요.
- 엔티티 id는 던전 전체에서 유일하다고 해석했다(switch targets가 방 간 참조를 허용하기 위해). 문서가 "방 안 유일"인지 "전체 유일"인지 명시하지 않았다.
- `params.lock` 값(열쇠 종류 이름)과 엔티티 종류별 필수 params(예: switch의 targets)는 아직 검증하지 않았다. 규칙을 정해 주면 추가한다.
- 시작/목표/연결 위치가 벽 타일 위인지, 연결이 문 엔티티와 맞는지 같은 의미 검증은 솔버(M2) 범위로 보고 넣지 않았다.
