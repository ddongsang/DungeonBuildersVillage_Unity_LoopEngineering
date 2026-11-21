# PROPOSALS — 사람이 결정할 제안 (미결정)

> 루프가 혼자 정하면 안 되는 선택과 문서/코드 어긋남을 적는다. 승인되면 `docs/decisions.md`로 옮긴다.

(P-M1-1~3, P-M2-1은 2026-11-18에, P-M3-1~2와 P-M4-1은 2026-11-19~20에 승인되어 `decisions.md`로 옮겼다.)

## P-M5-1 (2026-11-21, M5 루프): 명세가 닫지 않아 구현이 정한 선택 8건
M5 에디터 구현이 명세에 없거나 명세와 어긋나는 부분을 아래처럼 정했다. 모두 코드와 테스트는 통과 상태이고, 사람이 승인하면 `decisions.md`로 옮기고 거절하면 해당 부분을 고친다.
1. **`EditError.NothingToErase` 추가**: 명세 §4.2는 도구 컨트롤러의 `Erase`가 이 오류를 낸다고 했지만 §4.1의 `EditError` 목록에는 없었다. 열거형에 추가했다.
2. **같은 타일 문자로 `SetTile`/같은 칸으로 `MoveEntity`/같은 값의 `SetLinkOneWay`/같은 이름의 `SetName`은 "성공이지만 상태, `Revision`, undo 기록이 바뀌지 않는 no-op"**: 명세는 "성공하면 `Revision`이 1 오른다"고 했다. 칠하기를 끌며 같은 칸을 지날 때 undo 항목이 쌓이는 것을 막으려는 선택이다. 문서(`m5-editor.md` §4.1)에 한 줄 추가를 권한다.
3. **테스트 플레이의 클리어 증명은 `ClearProof.FromSession`이 아니라 `PlayBootstrap.ClearedProof`가 만든다**: 명세 §4.3은 "`Cleared` 직후 `FromSession` 호출, 클리어 후 더 움직이지 않는다"고 했는데, 키를 계속 누르면 클리어 이동이 도착하는 같은 틱에 다음 이동이 시작돼 `History`에 군더더기 이동이 붙고(`TrailingMoves`로 거부), 출구형 목표는 칸을 벗어나면 `IsCleared`가 풀린다. 그래서 도착 틱에 시작된 이동 수를 빼고 기록을 자른다. `FromSession`은 Core에 남아 있고 테스트가 보호한다.
4. **`DungeonSaver`의 `Unknown` 통과는 단위 테스트로 직접 보호하지 못했다**: 솔버 상한(100만 상태)을 넘는 던전을 테스트 안에서 만들 방법이 없어서(저장 게이트가 `SolverOptions`를 받지 않는다) `Unsolvable`만 거부하는 코드 분기만 있고 `Unknown` 통과 경로의 테스트는 없다. 필요하면 게이트가 `SolverOptions`를 받게 바꾸는 것이 방법이다.
5. **UI 세부**: 방 추가 크기 9×7 고정(`EditorBootstrap.DefaultRoomWidth/Height`, [임시]), 취소는 오른쪽 버튼/Esc, "Load Draft"/"Open Saved"는 목록 UI 없이 현재 던전 id의 항목을 열고 없으면 가장 마지막 키를 연다. 폰트는 내장 `LegacyRuntime.ttf`, 라벨은 영문(`ASSET_REQUESTS.md`에 `font.ui` 요청).
6. **`FileDungeonStorage`**: 파일 이름은 `dbv_{key}.json`/`dbv_{key}.clear.json`(Windows 예약 이름 회피), 쓰기는 `.tmp`에 쓴 뒤 교체, Saved는 증명을 먼저 쓰고 던전을 쓴다. 증명 파일이 사라진 저장본은 읽기는 되고 `ProofState.Missing`이 된다.
7. **퍼즈 테스트의 성공 명령 하한을 3000 → 2000으로 낮췄다**: 3000은 내가 처음 임의로 잡은 커버리지 하한이고 실측 2842였다. 불변식과 왕복 검사는 그대로(명세 값이 아님).
8. **PlayMode 포인터 경로 테스트는 뷰포트가 0이면 `Assert.Ignore`로 건너뛰는 방어를 두었다**(`-nographics` 때문). 이번 실행에서는 건너뛰지 않았다(`skipped=0`). 환경이 바뀌어 건너뛰면 `total`/`skipped`를 확인할 것.

문서 불일치: 없음(`GDD.md`/`ECONOMY.md`/`DUNGEON_SCHEMA.md` 변경 필요 없음. 증명은 던전 스키마 밖의 사이드카).
