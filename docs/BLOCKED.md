# BLOCKED.md — 루프가 멈춘 이유와 사람이 정할 것

> 루프(`/goal`)가 막혀서 멈췄을 때 원인, 시도한 것, 필요한 결정을 적는다. 풀리면 지운다.

## 2026-12-22: M6.7 넉백 슬라이드 루프, Unity 라이선스 만료(코드 198)

- **원인**: `scripts/test-unity.ps1`이 종료 코드 198(`No valid Unity Editor license found`, `com.unity.editor.headless was not found`)로 실행되지 않았다. Unity Hub 로그인이 풀린 것이다. 테스트 실패가 아니라 "실행 못 함"이다.
- **시도한 것**: 로그(`Logs/cli/unity-EditMode.log`)로 원인 확인. 재시도는 같은 결과라 하지 않았다.
- **정정(2026-12-22)**: 아래 "커밋하지 않았다"는 틀렸다. 앞서 스테이징해 둔 Core 코드가 문서 커밋 `a1ddfa4`에 함께 들어갔다(루프의 실수, push 전이라 기록으로만 정정). Core 파일은 `test-core.ps1` 1034/1034로 검증된 상태이고, 아직 커밋되지 않은 것은 Unity 쪽 변경(`FeelSetting`, `PlayBootstrap`, `FeelPanel`, `UiText`, `CombatDataFilesTests`, `CombatFeelGroundTests`)뿐이다. 새 에셋의 `.meta`(`TerrainData.csv`, `Slide.cs`, 새 시험 파일 2개)는 아직 없으니 최종 커밋(Unity 실행 뒤)에 같이 넣어야 한다.
- **영향**: Core 구현과 Core 시험은 끝났고 `test-core.ps1` 1034/1034로 통과했다. 그러나 (1) 새로 만든 Unity 쪽 코드(`FeelPanel`, `PlayBootstrap`, `FeelSetting`, `UiText`)와 새 시험(`CombatFeelGroundTests`, `CombatDataFilesTests` 수정)은 컴파일과 실행을 못 봤다. (2) 새 에셋(`TerrainData.csv`, `Slide.cs`, `CombatSlideTests.cs`, `CombatFeelGroundTests.cs`)의 `.meta`는 Unity가 만드는 것이라 아직 없다. `.meta`를 손으로 만들면 안 되고, 없이 커밋하면 PR 검사의 `.meta` 짝 검사가 실패한다. 그래서 **코드는 커밋하지 않고 작업 트리에 그대로 두었다**(단, Core 부분은 `git add`만 되어 있다).
- **필요한 결정**: 사람이 Unity Hub에 로그인한다. 그 뒤 "이어서 해줘"라고 하면 `test-unity.ps1`(EditMode, PlayMode)을 돌려 결과를 보고, 실패가 있으면 고치고, 생긴 `.meta`와 함께 커밋한다.
