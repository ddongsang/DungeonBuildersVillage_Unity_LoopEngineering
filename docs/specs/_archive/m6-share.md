# M6 공유 (Core) — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-12-09 (결정 4개 확정 2026-11-27, 같은 날 구현. 화면은 m6-2-share-ui.md에서 사람 점검 완료)
> Unity UI는 이 명세의 범위 밖이다(M6.2에서 따로 쓴다).

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

## 1. 목적
던전을 파일/텍스트 코드로 내보내고(export) 다른 사람이 만든 것을 가져오는(import) Core 규칙을 만든다. 가져오는 쪽은 받은 내용을 **전혀 신뢰하지 않고** 구조 검증, 솔버, 클리어 증명 재생을 모두 다시 통과시킨 것만 받아들인다. 이 단계가 끝나면 M7(클라우드)은 같은 포맷을 네트워크로 옮기기만 하면 된다.

## 2. 범위
- **포함**: 공유 포맷(봉투), 공유 코드 인코딩/디코딩(크기 한도, 압축 폭탄 방어), 내보내기 게이트, 가져오기 게이트, 가져온 던전 전용 저장 종류, 오류 코드, 전부 Core 테스트.
- **범위 밖**: Unity UI(파일 선택, 클립보드, 가져온 던전 목록, 탐험 화면 연결) = M6.2. 서버/업로드/탐험 기록/Gold 환류(M7). 서명이나 암호화로 위조를 막는 것(증명 재생으로 클리어 가능성만 보증한다). 가져온 던전 수정(재저장은 하지 않는다).

## 3. 기준 문서
- `docs/design/GDD.md` §8 M6, `docs/specs/DUNGEON_SCHEMA.md`(한도, 읽기 규칙), `docs/specs/_archive/m5-editor.md` §4.4(저장 게이트, 증명), `docs/specs/_archive/m5-3-room-preset.md` §4.5(파일 크기 한도와 `{schemaVersion, ...}` 봉투 선례)
- 기존 코드: `DungeonLoader.Load`(읽기 + 구조 검증), `DungeonSolver.Solve`, `ClearProofVerifier.Verify`, `ClearProofJson`, `IDungeonStorage`/`StorageKey`

## 4. 규칙과 모델

### 4.1 공유 봉투 (JSON)
```json
{ "schemaVersion": 1, "dungeon": { ...DUNGEON_SCHEMA 그대로... }, "proof": { ...ClearProof 그대로... } }
```
- 알 수 없는 최상위 필드, 버전 불일치, `dungeon`/`proof` 누락은 거부한다(던전 읽기 규칙과 같은 엄격함). 봉투 읽기는 `ShareReader`(Newtonsoft, `MaxJsonDepth`와 파일 크기 한도 적용)가 맡고, 안쪽 던전과 증명은 **기존 읽기 코드를 그대로** 쓴다(규칙을 복제하지 않는다).
- 봉투 전체 바이트 한도 `MaxShareBytes` = `MaxFileBytes + ClearProof.MaxJsonBytes + 여유` [임시].

### 4.2 공유 코드 (텍스트)
- 형식: `DBV1:` + base64url(GZip(봉투 UTF-8)). 채팅에 붙여넣을 수 있는 한 줄 문자열이다. 파일로는 봉투 JSON을 그대로 쓴다(`.json`).
- 디코딩 방어: 코드 길이 한도 `MaxShareCodeChars` 확인 → base64url 문자 집합 확인 → 압축 해제는 **출력 바이트가 `MaxShareBytes`를 넘는 즉시 중단**(압축 폭탄) → 그 뒤 봉투 읽기. 어느 단계든 예외를 밖으로 내지 않고 `ShareError`로 돌려준다.
- `System.IO.Compression.GZipStream`만 쓴다(새 패키지 없음, Unity 호환).

### 4.3 내보내기 게이트 `ShareExporter.Export(storage, key)`
순서대로 검사하고 첫 실패에서 부수 효과 없이 돌아온다(저장소 읽기 전용).
1. 키 형식(`StorageKey`) 2. `Saved`에서 읽기 3. `DungeonLoader.Load` 4. 솔버가 `Unsolvable`이 아님 5. `ClearProofVerifier.Verify` 통과 6. 봉투 만들기 → (코드가 필요하면) 인코딩, 결과가 한도 이내.
- 위 3~5는 저장 때 이미 통과했지만 파일이 바뀌었을 수 있으므로 **다시 한다**(GDD "업로드 전 솔버 재검증").
- 휴면 여부는 보지 않는다(휴면은 마을 경제 상태이고 던전 데이터 공유와 무관) [임시, §8-3].

### 4.4 가져오기 게이트 `ShareImporter.Import(text, storage)`
입력은 공유 코드 또는 봉투 JSON(`{`로 시작하면 JSON, `DBV1:`로 시작하면 코드, 둘 다 아니면 `UnknownFormat`). 순서대로 검사하고 첫 실패에서 부수 효과 없이 돌아온다.
1. 크기/형식 2. 코드 디코딩 3. 봉투 읽기 4. `DungeonLoader.Load`(읽기 오류와 구조 오류를 `InvalidDungeon`으로 묶고 상세는 목록으로 노출) 5. 솔버(`Unsolvable` 거부, `Unknown`은 증명이 통과하면 허용) 6. 증명 재생 7. 저장 키 정하기 8. 쓰기.
- **저장 종류**: `StorageKind.Imported`를 추가한다. 가져온 던전은 `Saved`와 섞이지 않는다(비용을 낸 내 던전과 남이 만든 던전은 규칙이 다르다: 유지비도 수정도 없다).
- **가져오기는 자원을 쓰지도 주지도 않는다**(Ledger를 받지 않는다). 탐험자는 건설 비용을 내지 않는다.
- **키 충돌**: 던전 `id`는 신뢰하지 않는 문자열이므로 키로 쓰지 않는다. 키는 `i` + 던전 내용 해시(§4.7, SHA-256 앞 12자 소문자 16진)로 만든다. 같은 내용을 다시 가져오면 같은 키라 덮어쓰기(멱등)이고, 내용이 다르면 다른 키다 [임시, §8-2].
- 반환: `ImportResult { Error, Key, ValidationErrors, ReadErrors, Proof }`.

### 4.7 증명의 의미와 한계, 내용 해시 (M7 대비)
- 증명은 결과 값이 아니라 **이동 기록**이고, 가져오는 쪽이 항상 새로 재생해서 판정한다.
- 증명이 보증하는 것은 "이 던전은 클리어 가능하다"뿐이다. **원본 그대로인지, 누가 만들었는지, 직접 클리어했는지는 보증하지 않는다.** 던전과 기록을 함께 맞춰 고친 파일(예: 고난이도를 쉽게 고침)은 통과한다. 위변조 방지(서명)는 이 명세의 범위 밖이다.
- 랭크와 보상은 M7 서버가 책임진다: 던전의 정체성은 **내용 해시**이고(고친 던전은 해시가 달라 원본의 기록을 이어받지 못한다), 원작자는 서버가 계정과 해시를 묶어 정하며, 보상 근거는 탐험자의 이동 기록을 서버가 재생한 결과다. 제작자의 증명은 업로드 자격에만 쓴다.
- **내용 해시의 정의**: 봉투에서 `dungeon`만 정규화한 JSON(`DungeonWriter.Write` 출력)의 UTF-8 바이트를 SHA-256한 값. 증명은 해시에 넣지 않는다(같은 던전의 다른 클리어 기록이 다른 던전이 되지 않게). 가져온 던전 키 = `i` + 이 해시 앞 12자. M7은 전체 64자를 쓴다. 이 정의를 바꾸지 않는다(바꾸면 M7 식별자가 깨진다).

### 4.5 오류 코드
`ShareError`: `None`, `TooLarge`, `UnknownFormat`, `BadEncoding`, `BadEnvelope`, `InvalidDungeon`, `NotSolvable`, `NotCleared`, `InvalidId`, `NotFound`, `StorageFailed`.

### 4.6 저장소 변경
- `StorageKind`에 `Imported` 추가, `MemoryDungeonStorage`가 처리한다(증명을 함께 저장: `Saved`와 같은 규칙, `proofJson` 필수).
- 기존 저장소 구현의 `switch`/분기에서 새 값을 빠뜨리지 않는다(`FileDungeonStorage`도 포함, 폴더는 `dungeons/imported`). 이 Unity 쪽 파일 변경은 최소(종류 하나 추가)이며 UI는 건드리지 않는다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | 기존 테스트 전부 통과, 새 테스트 40개 이상 | `powershell -File scripts/test-core.ps1` | 실패 0, 통과 731개 이상 |
| 2 | 왕복: 내보낸 코드/JSON을 가져오면 같은 던전(`DungeonWriter.Write` 문자열 동일)과 유효한 증명 | 위와 같음(`ShareRoundTripTests`) | 통과 |
| 3 | 거부 목록(§6) 전부 해당 `ShareError`로 거부, 거부 때 저장소 변화 없음 | 위와 같음(`ShareImportRejectTests`) | 통과 |
| 4 | 압축 폭탄(작은 코드 → 한도 초과 출력)이 `TooLarge`로 끝나고 한도의 2배 이상을 메모리에 만들지 않음 | 위와 같음 | 통과 |
| 5 | 무작위 변이 시험: 유효 코드의 임의 문자/바이트를 바꾼 1000개(시드 고정)가 예외 없이 `None` 또는 오류 코드 중 하나로 끝나고, `None`이면 저장된 결과가 모두 검증/솔버/증명을 통과 | 위와 같음 | 통과, 예외 0 |
| 6 | 순수성: Core에 `UnityEngine`, `DateTime.Now/UtcNow`, `System.Random` 없음 | 순수성 점검(CLAUDE.md 규칙 7) | 출력 없음 |
| 7 | 규칙 복제 없음: 새 파일이 검증/솔버/증명 규칙을 직접 구현하지 않고 기존 `DungeonLoader`/`DungeonSolver`/`ClearProofVerifier`만 호출 | `Get-ChildItem Assets/Scripts/Core/Dungeon/Share -Recurse -Filter *.cs \| Select-String 'TryStep\|PuzzleModel\|IsWall'` | 출력 없음 |
| 8 | Unity 호환(`StorageKind` 추가가 Unity 쪽을 깨지 않음, NUnit 호환) | `powershell -File scripts/test-unity.ps1`(EditMode, PlayMode) | 종료 코드 0, PlayMode `total` > 0 |
| 9 | 기존 테스트 기대값 변경 없음 | `git diff --stat -- Assets/Tests` 에서 기존 파일의 기대값 줄 변경 없음 | 새 파일과 `StorageKind` 분기 추가만 |

## 6. 검증 데이터
- 유효 샘플: 기존 `Assets/Tests/Core/Samples/dungeon/`의 해결 가능 샘플 + 최대 크기에 가까운 던전(방 30개) 1개를 증명과 함께 내보내고 가져온다.
- **거부 목록**(각각 기대 오류): 빈 문자열/공백(`UnknownFormat`), `DBV2:`(`UnknownFormat`), 잘못된 base64url 문자(`BadEncoding`), 깨진 GZip(`BadEncoding`), 한도 초과 코드 길이(`TooLarge`), 압축 폭탄(`TooLarge`), 봉투에 알 수 없는 필드/버전 2/`dungeon` 누락/`proof` 누락(`BadEnvelope`), 안쪽 던전의 알 수 없는 필드·한도 초과(`InvalidDungeon`), 깊은 중첩(봉투 스캔이 먼저 걸러 `BadEnvelope`; 던전은 봉투 안이라 중첩 한도가 한 단계 더 빡빡하다), 구조 오류(벽 위 시작 등, `InvalidDungeon`), 풀 수 없는 던전 + 그럴듯한 증명(`NotSolvable`), 풀 수 있는 던전 + 다른 던전의 증명/한 수 바꾼 증명/클리어 못 하는 증명/뒤에 이동이 붙은 증명(`NotCleared`), `proof`가 한도(`MaxMoves`) 초과(`BadEnvelope` 또는 `NotCleared` 중 기존 `ProofReadError` 매핑을 따름), 던전 `id`에 `../`나 경로 문자가 있어도 **키는 해시라 안전**(성공하고 저장 경로가 저장소 밖으로 나가지 않음). 해시 시험: 증명만 다른 두 봉투는 같은 키, 던전을 한 칸만 바꾸면 다른 키, 해시는 고정 입력의 골든 값과 일치.
- **불변식**: (1) 가져오기는 Ledger를 쓰지 않는다. (2) 거부된 입력은 저장소를 바꾸지 않는다. (3) 같은 입력은 같은 키와 같은 결과(결정성, 같은 입력 두 번 = 저장소에 1개). (4) 내보내기는 저장소를 바꾸지 않는다. (5) 어떤 입력도 예외를 밖으로 내지 않는다.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 봉투 최대 바이트 `MaxShareBytes` | `MaxFileBytes + ClearProof.MaxJsonBytes + 4096` | `Core/Dungeon/Share/ShareLimits.cs` |
| 공유 코드 최대 길이 `MaxShareCodeChars` | 상한 계산값(압축 후 최악 길이를 감안해 `MaxShareBytes`의 약 1.4배) | 위와 같음 |
| 코드 접두사 | `DBV1:` | 위와 같음 |
| 가져온 던전 키 길이 | `i` + SHA-256 앞 12자 (해시 정의 자체는 §4.7, 바꾸지 않음) | `ShareImporter` |

## 8. Open Questions
> 루프는 임의로 정하지 않는다. 사용자가 정한 뒤 이 목록을 비운다.
(비어 있음. 2026-11-27에 사람이 아래 4개를 확정했다.)
- 확정 1. 증명(이동 기록)을 공유에 **포함**한다. 의미와 한계는 §4.7.
- 확정 2. 가져온 던전 키는 **내용 해시**다(목록에서는 `name`으로 구분).
- 확정 3. **휴면 던전도** 내보낼 수 있다(M7 업로드에서 막을지는 그때 정한다).
- 확정 4. 가져온 던전은 이번에는 **내 에디터에서 수정할 수 없다**(소유권/저작자 문제는 M7 이후).

## 9. 제약
Core는 UnityEngine 참조 금지, 새 패키지 금지(`System.IO.Compression`, `System.Security.Cryptography`는 표준 라이브러리), 결정성(압축 출력은 비교에 쓰지 않는다: 왕복은 디코딩 결과로 비교하고 코드 문자열 자체는 비교하지 않는다. 키 해시는 압축이 아니라 **정규화한 `dungeon` JSON**에서 계산한다, §4.7). 새 파일은 `Assets/Scripts/Core/Dungeon/Share/`(asmdef `DBV.Core`). 규칙을 새로 만들면 그것을 지키는 테스트를 같은 변경에 넣는다. 기존 테스트 기대값을 바꾸지 않는다.

## 10. 구현 상태와 `/goal`
- 구현 커밋: `8af1ba3`(feat: M6 공유 Core, 내보내기/가져오기 게이트). 2026-12-09 보관.
- `/goal` 프롬프트: `docs/specs/_archive/m6-share.md`를 만족시킨다. 상한과 마감은 `LOOPS.md` 형식을 따른다. 종료 시 `end-of-day`를 루프 모드로 실행한다. (§8이 비워진 뒤에만)
