# PROPOSALS — 사람이 결정할 제안 (미결정)

> 루프가 혼자 정하면 안 되는 선택과 문서/코드 어긋남을 적는다. 승인되면 `docs/decisions.md`로 옮긴다.

(P-M1-1~3, P-M2-1은 2026-11-18에, P-M3-1~2는 2026-11-19에 승인되어 `decisions.md`로 옮겼다.)

## P-M4-1: PlayMode 테스트 asmdef를 Editor 전용에서 모든 플랫폼으로 (필수, 완료 조건 10 차단)
- **무엇**: `Assets/Tests/Unity/PlayMode/DBV.Unity.PlayTests.asmdef`의 `includePlatforms`를 `["Editor"]`에서 `[]`로 바꾼다. `references`에서 `UnityEditor.TestRunner`는 빼도 된다(테스트 코드의 `AssetDatabase` 사용은 `#if UNITY_EDITOR`로 감싸 두었다).
- **왜**: Unity는 Editor 전용 어셈블리를 PlayMode 테스트로 보지 않는다. 명세 §8 A3(`Editor 플랫폼에서 PlayMode로 실행`)가 틀렸다. 실제로 `test-unity.ps1 -Platform PlayMode`가 `total=0 passed=0`, 종료 코드 0으로 끝났다(테스트 0개라 통과로 치면 안 된다). 같은 asmdef의 테스트 6개는 EditMode 실행에 잡혀 지금은 거기서 돌고(391개 중 포함, 전부 통과), `Destroy` 대신 `ViewObjects.Dispose`를 써서 편집 모드에서도 안전하게 했다.
- **필요한 것**: asmdef는 `deny`라 에이전트가 못 고친다. 사람이 위 한 줄을 고친 뒤 `powershell -File scripts/test-unity.ps1 -Platform PlayMode`를 돌려 6개(시나리오 5개 + 잘못된 던전 거부)가 통과하는지 본다. 바꾸면 이 테스트들은 EditMode 실행에서 빠지고 PlayMode에서만 돈다.
- **대안**: 그대로 두면 시나리오 테스트는 EditMode에서만 검증된다(실제 PlayMode 환경에서는 검증 안 됨). 조건 10은 "미충족"으로 남는다.
