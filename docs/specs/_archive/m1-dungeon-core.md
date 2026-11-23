# M1 던전 코어(나머지) — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-11-23
> 이 명세를 기준으로 `/goal`이 구현하고 검증한다.

## 0. 루프 준비 점검 (모두 체크되어야 무인 루프에 넘긴다)
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

→ **루프에 넘길 수 있음**

## 1. 목적
던전 JSON 파일(신뢰하지 않는 입력)을 엄격하게 읽고 쓰는 계층, 방 그래프, `item_bomb` 엔티티를 추가해 GDD §8 M1 완료 조건(왕복 테스트, 알 수 없는 필드/버전/한도 초과 거부)을 만족시킨다. 모델과 Validator는 이미 있다.

## 2. 범위
- **포함**: `DungeonReader`(문자열 → `DungeonData`), `DungeonWriter`, `DungeonLoader`(읽기 + Validator), `RoomGraph`, `EntityType.ItemBomb`, 샘플 파일과 테스트.
- **범위 밖**: 솔버, 경제, Unity 쪽 코드, 디스크 파일 입출력(Reader는 문자열만 받는다), 의미 검증(시작/목표가 벽 위인지 등은 M2).

## 3. 기준 문서
- `specs/DUNGEON_SCHEMA.md` §1, §2
- `decisions.md`: Newtonsoft 단일 스택, 엔티티 id/params 규칙, 2026-11-17 항목들
- `design/GDD.md` §5, §8

## 4. 규칙과 모델
위치: `Assets/Scripts/Core/Dungeon/`. 아래 이름은 권장이며, 같은 의미면 바꿔도 된다.

**Reader** `DungeonReader.TryRead(string json, out DungeonData data, out List<ReadError> errors)`
- `ReadError` = `ReadErrorCode` + 경로(예: `rooms[0].entities[2].pos`) + 메시지. 입력이 어떤 문자열이든 예외를 던지지 않고 오류 목록으로 돌려준다.
- 순서: (1) UTF-8 바이트 수 > `MaxFileBytes` → `FileTooLarge` (파싱 전). (2) `JToken`으로 파싱(`MaxDepth`, `DateParseHandling.None`, 중복 키는 오류) → 실패 시 `InvalidJson`/`DepthExceeded`. (3) 직접 짠 엄격 매핑.
- 거부 규칙 (자동 형 변환 금지, 키는 대소문자 구분):
  - 최상위가 객체가 아님 → `NotAnObject`
  - 모르는 필드(모든 객체 수준, `params` 포함) → `UnknownField`
  - 중복 키 → `DuplicateField`
  - 필요한 필드 없음 → `MissingField`
  - 타입이 다름(정수 칸에 소수/문자열/null/불리언, 문자열 칸에 숫자 등) → `WrongFieldType`
  - 모르는 엔티티 type → `UnknownEntityType`, 모르는 goal type → `UnknownGoalType`
  - 표준이 아닌 JSON → `InvalidJson` (후행 쉼표, 작은따옴표 문자열, 따옴표 없는 키, 주석, `NaN`/`Infinity`/범위를 넘는 수, 빈 원소 `[1,,2]`, 최상위 뒤 추가 텍스트). 규칙의 정본은 `DUNGEON_SCHEMA.md` §2.1
- 링크의 `oneWay`는 선택 필드(불리언만 허용, 그 외 `WrongFieldType`). 모델은 `Link.OneWay`(기본 false).
- 읽는 것: `pos`는 정수 2개 배열, `size`는 `{w,h}`, `tiles`는 문자열 배열, `params`는 `lock`(문자열)과 `targets`(문자열 배열)만.
- **Validator는 Reader가 호출하지 않는다.**
- JSON 라이브러리 타입은 이 계층 밖으로 새지 않는다(`DungeonData`는 JSON을 모른다).
- 엔티티 type 문자열 ↔ `EntityType` 매핑과 goal type 매핑은 각각 코드 한 곳에서만 정의한다(snake_case: `key_small`, `item_bomb` 등).

**Loader** `DungeonLoader.Load(string json)` = Reader → 오류 없으면 `DungeonValidator`. 결과는 읽기 오류 목록 또는 검증 오류 목록 또는 성공(`DungeonData`).

**Writer** `DungeonWriter.Write(DungeonData)` → 문자열. 필드 순서 고정(스키마 §1 순서), 들여쓰기 2칸, `tiles`는 행마다 한 줄 문자열, `params`는 없으면 생략, 링크의 `oneWay`는 `true`일 때만 쓰고 `false`면 생략, `cost`/`upkeep`은 절대 쓰지 않는다. 같은 데이터는 항상 같은 문자열(결정적).

**RoomGraph** `RoomGraph.Build(DungeonData)`: 노드는 방(`rooms` 순서), 간선은 `links`(기본 양방향, `oneWay`면 `from`→`to` 방향만). 방이 인접할 필요는 없다.
- `Neighbors(roomId)`(rooms 순서, 방향을 따름), `IsReachable(from, to)`, `UnreachableRooms(startRoomId)`.
- 문/열쇠는 무시하고 연결만 본다. 존재하지 않는 방 id는 조용히 무시하지 않고 `ArgumentException`.

**ItemBomb** `EntityType.ItemBomb` 추가(JSON `item_bomb`). params를 가질 수 없다(기존 `ParamsNotAllowed` 규칙). 한도는 기존과 같다.

**한도** `DungeonLimits`에 `MaxFileBytes = 262144`, `MaxJsonDepth = 16`을 추가한다 [임시].

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | 기존 57개를 포함해 전체 통과, 신규 테스트 포함 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 90개 이상 |
| 2 | Reader 비정상 샘플이 각각 의도한 `ReadErrorCode`를 낸다 | 위와 같음 | 샘플 테스트 전부 통과(§6의 필수 목록이 모두 존재) |
| 3 | 정상 샘플은 `Load` 성공, 왕복(`Write`→`Read`→`Write`)에서 모델이 같고 문자열이 같다 | 위와 같음 | 통과 |
| 4 | 어떤 입력에도 예외가 없다(정상 샘플을 잘라낸 모든 prefix 테스트) | 위와 같음 | 통과 |
| 5 | `ItemBomb`을 Validator가 받아들이고 params를 거부한다 | 위와 같음 | 통과 |
| 6 | Core가 Unity/시간/난수를 직접 쓰지 않는다 | `Get-ChildItem Assets/Scripts/Core -Recurse -Filter *.cs \| Select-String -Pattern '^\s*[^/\s].*(UnityEngine\|DateTime\.(Now\|UtcNow)\|System\.Random)'` | 출력 없음(`//`, `///` 주석 줄은 패턴이 제외한다) |
| 7 | Unity에서도 통과 | `powershell -File scripts/test-unity.ps1` | 종료 코드 0. 10/11/198이면 "실행 못 함"과 사유 보고 |

## 6. 검증 데이터
위치 `Assets/Tests/Core/Samples/dungeon/`. 테스트는 `[CallerFilePath]`로 경로를 찾는다(csproj/asmdef 변경 불필요, 순수 NUnit).
- `valid/*.json` 5개 이상: 최소 던전, 모든 엔티티 type을 쓴 다방 던전, 한글 이름, 한도 경계값(방 30개, 이름 40자), `oneWay` 링크와 서로 떨어진 방 연결을 쓴 던전(왕복에서 `oneWay` 보존, `RoomGraph`가 방향을 따르는지 테스트).
- `invalid/read_<ReadErrorCode>_<설명>.json`(파일명에서 기대 코드를 읽는다):
  - `NotAnObject`, `InvalidJson`, `DuplicateField`, `MissingField`, `UnknownEntityType`, `UnknownGoalType`
  - `UnknownField`: 최상위/방/엔티티/params 각 1개
  - `WrongFieldType`: 소수, 문자열, null 각 1개, 문자열 `oneWay` 1개
  - `FileTooLarge`와 `DepthExceeded`는 크기 때문에 테스트 코드에서 문자열을 생성한다.
- `invalid/validate_<ValidationCode>_<설명>.json` 3개 이상(`Load`가 Validator 오류를 돌려주는지).
- 불변식:
  1. 모든 `valid` 샘플은 Validator 오류 0.
  2. `Write`는 결정적.
  3. Reader는 어떤 prefix에서도 예외 없음.
  4. `RoomGraph` 결과 순서는 `rooms` 순서.
- 참고: `test-unity.ps1`이 샘플의 `.meta`를 생성하면 샘플과 같은 커밋에 넣는다(직접 편집 금지).

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| JSON 깊이 한도 | 16 (정상 파일은 약 8단계) | `DungeonLimits.MaxJsonDepth` |
| 파일 크기 한도 | 256 KB | `DungeonLimits.MaxFileBytes` |
| 기타 한도(방/엔티티/크기/이름) | 기존 값 | `DungeonLimits` |

## 8. Open Questions
(없음)

## 9. 제약
- Core는 UnityEngine 참조 금지, 새 패키지 금지(Newtonsoft는 이미 있음).
- `*.asmdef`, `*.csproj`, `Packages/manifest.json` 수정 금지(수정이 필요해 보이면 `PROPOSALS.md`에 쓰고 멈춘다).
- 규칙마다 같은 변경에서 테스트를 만든다. 테스트의 기대값을 바꿔 통과시키지 않는다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `63f9f51`(Reader/Writer/Loader/RoomGraph). 구현 선택은 `decisions.md` 2026-11-18 항목에서 승인.
- `/goal` 프롬프트: `docs/LOOPS.md`의 "M1 던전 코어(나머지)"를 따른다.
