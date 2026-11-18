# PROPOSALS — 사람이 결정할 제안 (미결정)

> 루프가 혼자 정하면 안 되는 선택과 문서/코드 어긋남을 적는다. 승인되면 `docs/decisions.md`로 옮긴다.

## 2026-11-18 · M1 루프

### P-M1-1. 순수성 점검 패턴이 기존 주석에 걸림
- 명세 `m1-dungeon-core.md` §5-6의 점검(`UnityEngine|DateTime.Now|DateTime.UtcNow|System.Random` 검색, 기대 "출력 없음")이 `Core/Common/IClock.cs:7`, `IRandom.cs:6`의 **주석**에 걸린다("직접 호출 금지" 안내 문구). 실제 코드 사용은 없다.
- 이 루프의 범위가 `Core/Dungeon`뿐이라 두 파일은 건드리지 않았다.
- 선택지: (a) 두 주석을 패턴에 안 걸리게 고쳐 쓴다, (b) 점검 패턴이 `//` 주석 줄을 제외하도록 명세를 고친다. 권장: (b). 점검이 "사용"을 보게 하는 쪽이 의도에 맞다.

### P-M1-2. Reader 엄격성은 명세보다 넓게 구현함
- Newtonsoft는 후행 쉼표, 작은따옴표 문자열, 따옴표 없는 키, `NaN`/`Infinity`, `1e999`, `[1,,2]`를 받아들인다. 신뢰하지 않는 입력이라 모두 `InvalidJson`으로 거부하도록 `DungeonReader`에 추가했다(`HasTrailingComma` 등). 명세 §4에는 이 목록이 없어 사람 확인이 필요하면 명세에 반영한다.

### P-M1-3. Unity NUnit과 dotnet NUnit의 제약 API 차이
- Unity 쪽 NUnit에서 `Does.Not.Contain(<enum>)`이 컴파일되지 않았다(`Has.None.EqualTo`로 대체). 앞으로 Core 테스트에서 컬렉션 부정 단언은 `Has.None.EqualTo`를 쓴다.
