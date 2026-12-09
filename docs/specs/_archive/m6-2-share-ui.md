# M6.2 공유 Unity UI와 마을 씬 — 구현 명세

> 상태: 구현됨 · 마지막 업데이트: 2026-11-27
> 앞 단계: `docs/specs/_archive/m6-share.md`(Core 게이트, 구현됨). 이 명세는 그 Core를 Unity 화면에 연결한다. 공유 규칙은 새로 만들지 않는다.
> 개정(2026-11-27): 마을 씬(씬 전환 + 입장 버튼만)을 이 명세에 포함, 탐험은 PlayScene으로, 가져오기/내보내기는 백그라운드 실행으로 확정.

## 0. 루프 준비 점검
- [x] (a) 열린 결정이 없거나, [임시] 값 하나로 격리돼 있다 (§7, §8)
- [x] (b) 완료 조건이 모두 명령 출력으로 판정된다 (§5, 사람 점검 1건은 §5-9로 분리)
- [x] (c) 검증 데이터(샘플, 라벨, 불변식)가 정의돼 있다 (§6)

## 1. 목적
내 던전을 공유 코드(클립보드)나 파일로 내보내고, 남이 준 코드/파일을 가져와 **마을의 가져온 던전 목록**에서 골라 탐험(플레이)할 수 있게 한다. 이를 위해 마을 씬(씬 전환과 입장 버튼만)을 만든다. 가져오기 판정은 전부 `ShareImporter`가 하고, Unity 쪽은 입출력(클립보드, 파일, 화면, 씬 이동)과 오류 문구만 맡는다.

출시 후 구조: M7에서는 같은 봉투(`{schemaVersion, dungeon, proof}`)를 서버에 올리고 내려받는다. 서버가 한 번 검증하지만 클라이언트도 내려받은 것을 `ShareImporter`에 그대로 통과시킨다(받은 것은 신뢰하지 않음). 그때 바뀌는 것은 **데이터 출처**(클립보드/파일 → 서버 응답)뿐이고, 가져온 던전 목록·탐험·삭제 UI와 백그라운드 실행 구조(§4.4)는 그대로 쓴다.

## 2. 범위
- **포함**: 마을 씬(`VillageScene`)과 씬 전환 흐름, 에디터의 내보내기 버튼, 마을의 가져온 던전 팝업(붙여넣기, 파일 받은 편지함, 목록, 탐험, 삭제), 플레이 씬의 가져온 던전 탐험과 마을 복귀, 백그라운드 실행기, 오류 문구표, 입출력 경계(`IClipboard`, `IShareFiles`, `ISceneLoader`)와 그 시험.
- **범위 밖**: 마을 화면의 내용물(자원 표시, 건물, 생산 표시; 마을 씬은 버튼 두 개뿐), 서버와 업로드, 탐험 기록·랭크·보상(M7), 가져온 던전 수정과 재저장(M6 확정 4), 네이티브 파일 선택 창과 드래그앤드롭(§8-1), 모바일 공유 시트, 한글 폰트(라벨은 영문 [임시], `m5-editor.md` §7 결정 유지), 던전 이름 입력 UI, 씬 전환 연출.

## 3. 기준 문서
- `docs/specs/_archive/m6-share.md` §4.2~§4.7(게이트, 저장 종류, 오류 코드), `docs/design/GDD.md` §8 M6
- `docs/specs/_archive/m5-3-room-preset.md` §4.7(팝업, 확인 대화창, Esc 순서 선례)
- 기존 코드: `ShareExporter.Export`, `ShareImporter.Import`, `ImportResult`, `StorageKind.Imported`, `FileDungeonStorage`(`imported` 폴더), `EditorBootstrap`(`PickKey`, `Save`, `DialogOpen`), `EditorUi`, `PresetPopup`/`ConfirmDialog`/`UiKit`, `PlayBootstrap.Initialize`, `UnityClock`, `Assets/Scenes/EditorScene.unity`, `PlayScene.unity`

## 4. 규칙과 모델

### 4.1 입출력 경계 (`DBV.Unity`, UnityEngine 최소 사용)
테스트가 실제 클립보드, 디스크, 씬 로드에 기대지 않도록 경계를 인터페이스로 둔다.
- `IClipboard { string GetText(); void SetText(string text); }` — 실구현 `SystemClipboard`(`GUIUtility.systemCopyBuffer`). 시험용 `FakeClipboard`. **메인 스레드에서만 호출한다**(§4.4).
- `IShareFiles`(고정 폴더 `{persistentDataPath}/dungeons/share/`):
  - `string ExportDirectory`(`share/export`), `string InboxDirectory`(`share/inbox`)
  - `bool TryWriteExport(string fileName, string text, out string fullPath)`: 임시 파일에 쓴 뒤 교체(`FileDungeonStorage`와 같은 방식), 예외를 밖으로 내지 않음.
  - `IReadOnlyList<ShareFileInfo> ListInbox()`: `*.json`만, 파일 이름순, 최대 `MaxInboxFiles`개. 항목은 파일 이름과 바이트 크기.
  - `bool TryReadInbox(string fileName, out string text, out ShareError error)`: **읽기 전에 파일 크기를 보고** `MaxShareCodeChars + 3`(BOM 여유)를 넘으면 읽지 않고 `TooLarge`(파일이 공유 코드 텍스트일 수도 있어 봉투 한도 `MaxShareBytes`보다 큰 코드 한도를 쓴다). 파일 이름은 폴더 안 이름만 허용(경로 구분자, `..` 거부). 읽기 실패는 `StorageFailed`.
- 실구현은 `FileShareFiles`(생성자에 루트 경로, 테스트는 임시 폴더). 모든 입출력 오류는 false/오류 코드로 돌려준다.
- `ISceneLoader { void Load(SceneId scene); }`, `enum SceneId { Village, Editor, Play }` — 실구현 `UnitySceneLoader`(`SceneManager.LoadScene`, 씬 이름은 상수 한 곳), 시험용 `FakeSceneLoader`(호출 기록).

### 4.2 가져온 던전 목록 `ImportedCatalog` (순수 C#, MonoBehaviour 아님)
- `Refresh(IDungeonStorage)`: `List(Imported)`의 각 키를 읽어 `DungeonLoader.Load`로 `name`과 방 수를 얻는다. **읽거나 검증이 안 되면 항목을 건너뛴다**(디스크 파일도 신뢰하지 않는다. 파일이 손으로 바뀌었을 수 있음). 항목: `Key`, `DisplayName`, `RoomCount`, `ShortHash`(키에서 `i` 뗀 앞 6자).
- `DisplayName` = `DisplayNames.Sanitize(name)`: 제어 문자와 서식 문자(양방향 제어 U+202A~U+202E, U+2066~U+2069 포함) 제거, 연속 공백 한 칸으로, 길이 24자 초과는 잘라 `…`, 비면 `(unnamed)`. 던전 이름은 신뢰하지 않는 입력이다.
- `MaxImported` = 50 [임시]. 가져온 던전이 이미 50개이면 새 가져오기를 하지 않고 `Imported list is full (50). Delete one first.`로 알린다(같은 내용의 재가져오기도 막는다: 키를 알기 전에 막는 단순함을 택함).

### 4.3 씬 구성과 전환 흐름 (마을 씬은 버튼 두 개뿐)
```
VillageScene ──Build Dungeon──▶ EditorScene ──Back to Village──▶ VillageScene
     └──Imported Dungeons 팝업 ─▶ Explore ─▶ PlayScene ──(클리어/Exit/Esc)──▶ VillageScene
```
- **`VillageScene`**(새, `VillageBootstrap` MonoBehaviour): 코드로 만든 최소 uGUI(`UiKit` 재사용). 버튼 `Build Dungeon`(→ Editor), `Imported Dungeons`(팝업 열기/닫기, §4.6). 상태 문구 줄 하나. 그 외 마을 내용물은 만들지 않는다.
- **`EditorScene`**: 가져온 던전 UI는 두지 않는다. 액션 버튼은 `Copy Code`, `Export File`(§4.5)과 `Back to Village`만 추가한다. `Back to Village`는 저장하지 않은 편집이 있으면 `ConfirmDialog`(`Leave without saving?` + `Leave`)로 묻는다(변경 여부는 기존 `Editor`의 되돌리기 기록/저장 상태로 판정, 새 규칙 없음). **씬을 떠나면 편집기 메모리 상태는 사라진다**(초안은 기존 `Save Draft`가 담당; 자동 저장은 하지 않는다).
- **`PlayScene`**: `PlayBootstrap`이 `SceneArgs.PendingExploreKey`가 있으면 `Imported`에서 읽어(`DungeonLoader.Load`가 다시 통과해야 함) 시작한다. 읽기/검증 실패나 키 없음이면 플레이를 시작하지 않고 마을로 돌아가며 `SceneArgs.Notice`에 사유를 남긴다. 종료(우상단 `Exit` 버튼, `Esc`)는 마을로 복귀한다. 클리어하면 바로 넘어가지 않고 결과 화면(`Cleared! (N moves)` + `Return to Village` 버튼, `Esc`)에서 입력을 멈추고 기다리며, 복귀할 때 `Cleared! (N moves)`를 마을 문구(상단 배너 5초 + 상태 줄)로 전달하고 **아무것도 저장하지 않는다**(증명도, 자원도, 기록도; 기록과 보상은 M7).
- **`SceneArgs`**(정적 홀더, 순수 C#): `PendingExploreKey`, `Notice`(마을이 한 번 보여 주고 지움). 씬 사이 전달은 이것뿐이다.
- **`SceneFlow`**(순수 C#, 인스턴스는 `ISceneLoader`를 받음): `ToEditor()`, `ToVillage(notice)`, `Explore(key)`. 키가 `StorageKey` 형식이 아니면 이동하지 않는다. 씬 이동 규칙이 이 한 곳에만 있다.
- 기존 `EditorBootstrap`의 테스트 플레이(`BeginTestPlay`)는 그대로 둔다(에디터 안 시험 플레이, 이 명세와 무관).
- `PlayScene`을 단독으로 열면(에디터에서 직접 실행) 지금처럼 인스펙터에 지정된 던전으로 동작해야 한다(기존 PlayMode 시험과 `_dungeon` 필드 경로 유지; `PendingExploreKey`가 없을 때만 기존 경로).

### 4.4 백그라운드 실행 (`ShareJobs`)
가져오기와 내보내기는 솔버(최대 상태 100만, 보조 시간 5초)와 증명 재생을 돌린다. 메인 스레드를 막지 않도록 워커에서 실행한다. 이 구조는 M7의 비동기 서버 요청과 같은 모양이다.
- `IJobRunner { void Run(Func<object> work, Action<object> onDone); }`처럼 **작업과 완료 콜백**을 받는다(정확한 시그니처는 구현 때 정하되 "작업은 워커, 완료는 메인"을 지킨다). 실구현 `ThreadPoolJobRunner`(`Task.Run`, 결과는 큐에 넣고 `Update`에서 메인 스레드가 꺼내 콜백 호출). 시험용 `ImmediateJobRunner`(같은 스레드에서 즉시 실행)와 `ManualJobRunner`(시험이 완료 시점을 직접 지정).
- **스레드 규칙**: 클립보드/Unity API는 메인 스레드에서만 부른다. 입력 문자열(클립보드 내용, 파일 내용)을 메인에서 읽고 문자열만 워커로 넘긴다. 워커는 `ShareImporter.Import(text, storage, clock)`/`ShareExporter.Export`만 부른다. `IClock`은 `UnityClock`(`DateTime.UtcNow`, 스레드 안전). **저장소 쓰기와 읽기는 워커에서 해도 되지만 같은 저장소에 동시에 두 작업을 시키지 않는다**: 한 번에 작업 하나(`Busy` 플래그)이고, 진행 중에는 가져오기/내보내기/삭제 버튼을 비활성화한다.
- 진행 중 문구 `Importing...`/`Exporting...`. 완료 콜백에서 목록을 새로 읽고 결과 문구를 보인다.
- 취소: Core 솔버에 취소 토큰이 없으므로 "마을을 떠나면 결과를 버린다"로 처리한다(콜백 대상이 파괴됐으면 무시). 솔버 자체는 기존 시간 한도에서 끝난다. 취소해도 이미 쓰인 가져온 던전은 목록에 남을 수 있고 이는 정상(멱등, 검증을 통과한 것만 쓰임).
- 워커 안의 예외는 밖으로 새지 않고 `StorageFailed`로 돌려준다(방어선). 가져오기 게이트는 어차피 예외를 내지 않는다.

### 4.5 에디터: 내보내기
- 액션 버튼 `Copy Code`, `Export File`. 둘 다 **현재 던전의 저장본**(현재 던전 id가 `Saved`에 있을 때만, `PickKey`처럼 다른 던전의 마지막 저장본으로 대신하지 않는다)을 §4.4 실행기로 `ShareExporter.Export`한다. 저장본이 없으면 `No saved dungeon to share. Save it first.` 저장 후 편집이 있으면 성공 문구에 `(unsaved edits are not included)`를 덧붙인다.
- `Copy Code`: 완료 콜백(메인)에서 `result.Code`를 `IClipboard.SetText`. 성공 문구 `Code copied (N chars)`.
- `Export File`: 완료 콜백에서 `result.EnvelopeJson`을 `export/{저장 키}_{해시 앞 8자}.json`으로 쓴다(`StorageKey` 통과 키 + 소문자 16진이라 안전). 성공 문구는 전체 경로를 보인다.
- 내보내기는 저장소와 Ledger를 바꾸지 않는다. 실패는 §4.7 문구표로.

### 4.6 마을: 가져온 던전 팝업 (`SharePopup`, `PresetPopup`과 같은 방식)
- 버튼 `Imported Dungeons`가 팝업을 연다/닫는다(바깥 클릭, Esc로 닫힘). 팝업 위쪽 줄: 탭 `Imported` / `Inbox`, 오른쪽에 `Paste Code`.
- `Paste Code`: `IClipboard.GetText()`(메인에서) → 길이 확인 → §4.4 실행기로 `ShareImporter.Import(text, Storage, Clock)`.
- `Imported` 탭: 줄마다 `{DisplayName}  #{ShortHash}  {RoomCount} rooms`, 버튼 `Explore`(→ `SceneFlow.Explore(key)`), 작은 `x`(삭제). 비면 `Nothing imported yet. Paste a code or use the Inbox tab.`
- `Inbox` 탭: 줄마다 `{파일 이름}  {크기}`, 누르면 `TryReadInbox` → 같은 가져오기. 비면 `Put .json files in:` + 폴더 경로.
- 삭제 `x`: 기존 `ConfirmDialog`로 `Delete this imported dungeon? This cannot be undone.` + 실행 버튼 `Delete`. 확인하면 `Storage.Delete(Imported, key)` 후 목록 새로 읽기.
- 성공 문구 `Imported: {DisplayName} (#{ShortHash})`. 같은 내용 재가져오기는 멱등이라 목록이 늘지 않으므로 목록 크기 비교로 `(already in list)`만 덧붙인다.
- 가져오기는 Ledger를 쓰지 않는다(마을/에디터 어디서도 가져오기 전후 잔액이 같아야 한다. 마을은 지금 원장이 없으므로 `VillageBootstrap`이 원장을 갖지 않는 것으로 보장).
- 대화창이 떠 있는 동안 뒤쪽 입력은 막고 `Esc` 순서는 **대화창 → 팝업 → (마을에서는 끝)**.
- 마을이 시작할 때 `SceneArgs.Notice`가 있으면 한 번 보여 주고 지운다(`Cleared! (N moves)`, `Imported dungeon is damaged` 등).

### 4.7 오류 문구표 (영문 [임시])
| ShareError | 문구 |
|---|---|
| TooLarge | `Too large to import` |
| UnknownFormat | `Not a dungeon share code or file` |
| BadEncoding | `Share code is damaged or incomplete` |
| BadEnvelope | `Share data is malformed` |
| InvalidDungeon | `Dungeon data is invalid` (+ 첫 구조 오류 한 줄이 있으면 덧붙임) |
| NotSolvable | `This dungeon cannot be cleared` |
| NotCleared | `The clear record does not clear this dungeon` |
| InvalidId / NotFound | `No saved dungeon to share. Save it first.` |
| StorageFailed | `Could not write the file` |
- 모든 `ShareError` 값은 표에 있어야 한다(새 값이 생기면 시험이 실패해 알려 줌, §6).
- 신뢰하지 않는 문자열(던전 이름)을 문구에 넣을 때는 항상 `DisplayNames.Sanitize` 결과를 쓴다.

### 4.8 EditorUi 변경
- 액션 버튼 추가: `Copy Code`, `Export File`, `Back to Village`(§4.3, §4.5). `ButtonCount`가 늘므로 기존 개수 단언은 사유와 함께 고친다. 패널 열 수(2)와 버튼 폭은 그대로이고 높이만 늘어난다. 화면에 넘치면 3열로 한다는 선택은 구현 때 보고 §8에 올린다(미리 정하지 않음).

### 4.9 씬 파일과 빌드 설정(사람 몫)
- 씬 YAML은 직접 편집하지 않는다. `VillageScene.unity`는 **사용자가 에디터에서 만든다**(빈 씬에 `VillageBootstrap`을 붙인 빈 오브젝트 하나; 에이전트는 `VillageBootstrap`이 씬 없이도 카메라/캔버스/이벤트 시스템을 스스로 만들도록 구현해 설정을 최소화한다). 필요하면 씬 생성 에디터 스크립트를 제안한다(사람 승인 후).
- 빌드 씬 목록(`ProjectSettings/EditorBuildSettings.asset`)에 `VillageScene`, `EditorScene`, `PlayScene`을 추가하는 것도 **사용자가 직접** 한다. 구현 완료 보고에 이 두 가지를 남은 할 일로 적는다. 에디터에서 씬을 열어 실행하는 점검은 빌드 목록 없이도 되지만, `SceneManager.LoadScene`은 빌드 목록에 없으면 실패하므로 씬 이동 사람 점검은 목록 등록 뒤에 한다.

## 5. 완료 조건
| # | 조건 | 판정 명령 | 기대 출력 |
|---|---|---|---|
| 1 | Core 회귀 없음 | `powershell -File scripts/test-core.ps1` | 실패 0, 757개 이상(Core는 이 명세에서 코드 변경 없음) |
| 2 | Unity EditMode(순수 시험 포함) | `powershell -File scripts/test-unity.ps1` | 종료 코드 0, 실패 0, 새 시험 반영 |
| 3 | Unity PlayMode(새 시나리오 포함) | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` | 종료 코드 0, `total` > 0(§6의 새 시나리오 포함, 이전 51보다 증가) |
| 4 | 순수성 | Core에 `UnityEngine`, `DateTime.Now/UtcNow`, `System.Random` 없음(CLAUDE.md 규칙 7) | 출력 없음 |
| 5 | 규칙 복제 없음(Unity 쪽) | `Get-ChildItem Assets/Scripts/Unity -Recurse -Filter *.cs \| Select-String 'DungeonSolver\|PuzzleModel\|DungeonValidator\|DungeonCosts\|TryDebit\|\.Credit\('` | 출력 없음(주석 포함 금지) |
| 6 | 가져온 던전 쓰기 경로 한 곳 | `Get-ChildItem Assets/Scripts/Unity -Recurse -Filter *.cs \| Select-String 'StorageKind\.Imported'` | `TryWrite`/`Write` 호출 없음(읽기, 목록, 삭제만. 쓰기는 `ShareImporter`만) |
| 7 | 메인 스레드 Unity API 격리 | `Get-ChildItem Assets/Scripts/Unity/Share* -Recurse -Filter *.cs \| Select-String 'systemCopyBuffer\|SceneManager'` | 각각 `SystemClipboard`, `UnitySceneLoader` 파일에서만 나옴(워커로 가는 코드에 Unity API 없음) |
| 8 | 기존 테스트 기대값 변경 없음 | `git diff --stat -- Assets/Tests` | 새 파일과 버튼 개수 단언 갱신(사유 기재)만 |
| 9 | 사람 점검 | 에디터에서 직접 | §6 맨 아래 점검 목록 |

## 6. 검증 데이터 (테스트)
- **EditMode(순수)**
  - `DisplayNames.Sanitize`: 정상, 제어 문자, 양방향 제어(U+202E)와 제로폭 문자, 빈 문자열/공백/null → `(unnamed)`, 25자 이상 잘림, 연속 공백 합침. 같은 입력은 같은 결과.
  - `FileShareFiles`(임시 폴더): 내보내기 쓰기 왕복, 같은 이름 덮어쓰기, `ListInbox`는 `*.json`만/이름순/최대 개수, 경로 이탈 이름(`..\x`, `a/b`, 절대 경로) 거부, **한도 초과 파일은 읽지 않고 `TooLarge`**(큰 파일을 실제로 만들어 확인), 없는 파일 `StorageFailed`.
  - `ImportedCatalog`: 정상 항목, 깨진 JSON/검증 실패 파일은 건너뜀, 이름 정리 적용, 방 수, 같은 이름 두 던전은 `ShortHash`로 구분.
  - `SceneFlow`/`SceneArgs`(가짜 로더): `ToEditor`, `ToVillage(notice)`, `Explore(key)`가 올바른 `SceneId`와 인자, 형식이 틀린 키(`../x`, 빈 문자열, null)는 이동하지 않음, `Notice`는 한 번 읽으면 비워짐.
  - `ShareJobs`: `Busy` 중 두 번째 요청 거부, 콜백은 완료 때 정확히 한 번, 작업 안 예외는 `StorageFailed`로 돌려줌, 마을을 떠난 뒤 완료되면 콜백 무시.
  - 문구표: `Enum.GetValues(typeof(ShareError))`의 모든 값이 문구를 가진다(`None` 제외).
- **PlayMode(시나리오)**: 클립보드/파일/씬 로더는 가짜, 실행기는 `ImmediateJobRunner`(별도 시나리오에서 `ManualJobRunner`), 저장소는 메모리.
  1. 에디터: 저장 → `Copy Code` → 가짜 클립보드에 `DBV1:` 코드.
  2. 마을: 그 코드를 `Paste Code` → `Imported` 목록에 1개, 같은 코드를 한 번 더 → 목록 1개 유지.
  3. 깨진 코드/빈 클립보드/한 글자 바꾼 코드 → 오류 문구, 목록·저장소 불변.
  4. `Export File` → 내보낸 파일을 `Inbox`로 옮겨 가져오기 → 같은 키.
  5. `Explore` → 가짜 로더가 `Play` 이동을 기록하고 `PendingExploreKey`가 그 키. `PlayBootstrap`이 그 키로 시작해 클리어 입력 후 `Village` 이동과 `Notice`(`Cleared!`). 저장소 Saved/Draft/Imported 목록과 원장은 탐험 전후 같음.
  6. `Exit`/`Esc`도 마을로 복귀. 팝업/대화창 `Esc` 순서(대화창 → 팝업).
  7. 삭제 `x` → 확인 대화창 → 확인하면 목록과 저장소에서 사라지고 취소하면 유지.
  8. 50개 한도: 가짜 저장소에 50개를 채우면 가져오기가 한도 문구로 거절되고 저장소 불변.
  9. 저장본이 없을 때 `Copy Code`/`Export File`은 문구만 보이고 클립보드 불변.
  10. 디스크에서 손상된 Imported 항목은 목록에서 빠지고, 키를 직접 지정해 `PlayScene`을 열어도 시작하지 않고 마을로 복귀 + 문구.
  11. **백그라운드**: `ManualJobRunner`로 완료를 미룬 동안 `Busy`, `Importing...` 문구, 버튼 비활성, 메인 스레드 프레임이 계속 진행(`Update` 호출 가능). 완료를 주면 목록이 갱신됨. 실제 `ThreadPoolJobRunner`로 한 번 돌려 완료 콜백이 메인 스레드(`Thread.CurrentThread` 비교)에서 호출됨을 확인.
  12. 에디터 `Back to Village`: 변경이 있으면 확인 대화창, 취소하면 머무름, 확인하면 `Village` 이동. 변경이 없으면 바로 이동.
  13. 기존 PlayScene 단독 경로(`PendingExploreKey` 없음)가 기존처럼 동작(기존 PlayMode 시험이 그대로 통과).
- **불변식**: (1) 가져오기/내보내기/탐험은 Ledger를 쓰지 않는다. (2) 거부된 입력은 저장소와 클립보드를 바꾸지 않는다. (3) 탐험은 Saved/Draft 저장소를 바꾸지 않는다. (4) 신뢰하지 않는 문자열은 화면에 쓰기 전에 정리된다. (5) 어떤 입력도 예외를 밖으로 내지 않는다(`IShareFiles`, 실행기, UI 경로 모두). (6) Unity API는 메인 스레드에서만 호출한다. (7) 한 번에 공유 작업은 하나다.
- **사람 점검(조건 9, 빌드 씬 목록 등록 뒤)**: 마을 → 에디터 → 마을 이동, 에디터에서 실제 `Ctrl+C`로 다른 앱에 붙여 넣기 → 다시 복사해 마을에서 `Paste Code`, 폴더에 파일 내보내고 `Inbox`로 가져오기, 가져온 던전 탐험 → 클리어 → 마을 복귀 문구, 가져온 던전을 지우고 다시 가져오기, 큰 던전(방 30개)을 가져올 때 화면이 멈추지 않는지, 라벨이 화면 밖으로 넘치지 않는지.

## 7. [임시] 값
| 값 | 현재 | 코드상 위치 |
|---|---|---|
| 가져온 던전 최대 개수 `MaxImported` | 50 | `ImportedCatalog` 상수 |
| 받은 편지함 파일 최대 표시 수 `MaxInboxFiles` | 50 | `FileShareFiles` 상수 |
| 이름 표시 최대 길이 | 24자 | `DisplayNames` 상수 |
| 공유 폴더 | `{persistentDataPath}/dungeons/share/{export,inbox}` | `FileShareFiles.CreateDefault` |
| 씬 이름 | `VillageScene`, `EditorScene`, `PlayScene` | `UnitySceneLoader` 상수 한 곳 |
| UI 라벨 | 영문 | `EditorUi`, `VillageBootstrap`, `SharePopup` |

## 8. Open Questions (사람이 정할 것)
> 루프는 임의로 정하지 않는다. 사람이 정한 뒤 이 목록을 비운다.
(비어 있음. 2026-11-27에 사람이 아래를 확정했다.)
- (확정, 2026-11-27) **파일 방식은 고정 폴더**: 내보내기는 `share/export`에 쓰고 경로를 보여 주며, 가져오기는 `share/inbox`에 사용자가 직접 넣은 파일을 `Inbox` 탭에서 고른다. 패키지 없음. 단점(폴더를 직접 열어야 함, 모바일 부적합)은 알고 있으며 서버(M7) 전의 주 경로는 코드(클립보드)다. 네이티브 파일 대화창은 이후 UI 정리 때 다시 검토한다.
- (확정, 2026-11-27) 탐험은 **마을 씬 → PlayScene**, 마을 씬은 씬 전환 + 입장 버튼만(별도 마일스톤 없이 이 명세에 포함). 공유 작업은 **백그라운드 실행**.

## 9. 제약
Core 변경 없음(필요해 보이면 멈추고 사람에게 묻는다). 새 패키지 금지. 시각은 `UnityClock`, 모든 시각 요소는 `ArtManifest` ID(팝업/줄 색 등 새 색이 필요하면 ID를 추가하고 `ArtManifestTests`를 같이 갱신). Unity 코드에서 `DungeonSolver|PuzzleModel|DungeonValidator|DungeonCosts|TryDebit|.Credit(` 문자열은 주석에도 쓰지 않는다. `Resources`는 `UnityEngine.Resources`와 겹치므로 `using CoreResources = DBV.Core.Economy.Resources;`. 지연 파괴 유령을 막으려고 `UiKit.Detach`로 떼어낸 뒤 파괴한다. 스레드: 워커에서 UnityEngine API를 부르지 않는다. 씬 파일(`*.unity`)은 직접 편집하지 않는다. 기존 테스트 기대값을 바꾸지 않는다(버튼 개수 단언은 사유 기재). `*.asmdef`와 `ProjectSettings`는 수정하지 않는다(필요하면 묻는다).

## 10. 구현 상태와 `/goal`
- 구현 커밋: `542164f`(1단계), `43be4e0`(2단계), `364ee52`(3단계), `55f9d5d`(4단계), `708d124`(5단계와 사람 점검 반영: 탐험 결과 화면, 마을 알림 배너, 샌드박스 자원 5000), `1717cc9`(마을 씬과 빌드 씬 목록). 사람 점검(§5-9)은 2026-11-27에 통과했고 이 문서는 보관했다.
- 구현 순서 권장: (1) 경계 인터페이스와 순수 클래스(`DisplayNames`, `ImportedCatalog`, `SceneFlow`, `ShareJobs`, `FileShareFiles`)와 EditMode 시험 → (2) 에디터 내보내기와 `Back to Village` → (3) `VillageBootstrap`/`SharePopup` → (4) `PlayBootstrap` 탐험 경로 → (5) PlayMode 시나리오. 한 번에 이어 가지 말고 대화 모드에서는 단계마다 확인한다.
- `/goal` 프롬프트: `docs/specs/_archive/m6-2-share-ui.md`를 만족시킨다. 상한과 마감은 `LOOPS.md` 형식을 따른다. 종료 시 `end-of-day`를 루프 모드로 실행한다.