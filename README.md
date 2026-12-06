# DungeonBuildersVillage (가칭)

마을에서 모은 자원으로 방 단위 퍼즐 던전을 만들고, 다른 사람이 그 던전을 탐험하는 것을 목표로 하는 3D 게임입니다.
Claude Code의 **루프 엔지니어링**(완료 조건을 정해 두고 AI가 반복 개발하는 방식)을 적용해 혼자 개발하고 있습니다.

<!-- 스크린샷/GIF: 에디터에서 던전 만들기, 플레이, 공유 코드 가져오기 -->

## 현재 상태

| 구분 | 내용 |
|---|---|
| 구현 | 던전 데이터·검증, 솔버, 경제 모델·시뮬레이터, 플레이 뷰, 던전 에디터, 공유 코드 내보내기·가져오기 |
| 부분 구현 | 마을 화면(현재는 던전 제작·가져온 던전으로 들어가는 화면) |
| 예정 | 전투, 마을 경영 화면, 온라인(저장·목록·탐험 기록) |

## 핵심 기술

- **순수 C# 게임 규칙**: `DBV.Core`는 `noEngineReferences` 어셈블리입니다. 시간(`IClock`)과 난수(`IRandom`)는 주입합니다.
- **솔버**: 던전의 퍼즐 레이어를 상태 공간 탐색(BFS)으로 검사합니다. 상태 수·시간 상한을 넘으면 `Unknown`으로 판정합니다.
- **공유와 입력 방어**: `DBV1:` 공유 코드(GZip + base64url). 가져올 때 형식·크기, 던전 검증, 솔버, 클리어 기록 재생을 다시 확인합니다.

## AI 개발 방식

- 작업 단위마다 명세(`docs/specs`)를 쓰고, **명령 출력으로 판정할 수 있는 완료 조건**을 붙여 `/goal`에 넘깁니다.
- 상한: 반복 횟수, 마감 시각, 주간 사용량. 같은 실패가 3번 이어지면 중단하고 원인을 기록합니다.
- `git push`, `git reset --hard`, 보호 파일 수정은 권한 설정(`.claude/settings.json`)으로 막습니다.
- 미결정 사항은 AI가 정하지 않고 제안 문서(`docs/PROPOSALS.md`)에 남깁니다.
- 같은 실수가 반복되면 프롬프트를 늘리지 않고 테스트나 검증기를 추가합니다.

자세한 규칙: [CLAUDE.md](CLAUDE.md), [docs/LOOPS.md](docs/LOOPS.md)

## 실행 방법

1. Unity `6000.3.23f1`로 프로젝트를 엽니다.
2. `Assets/Scenes/VillageScene.unity`를 열고 Play를 누릅니다.
3. `Build Dungeon`으로 던전을 만들고, `Copy Code`로 만든 코드를 `Imported Dungeons` → `Paste Code`로 가져와 탐험합니다.

| 조작 | 키 |
|---|---|
| 이동 | WASD, 방향키, 게임패드 스틱 |
| 상호작용(블록 리셋) | F |
| 재시작 | R |
| 나가기·닫기 | Esc |

## 테스트

| 종류 | 통과 수 (2026-11-27 기록) | 실행 |
|---|---|---|
| Core | 757 | `powershell -File scripts/test-core.ps1` (.NET 10 SDK) |
| EditMode | 915 | `powershell -File scripts/test-unity.ps1 -Platform EditMode` |
| PlayMode | 92 | `powershell -File scripts/test-unity.ps1 -Platform PlayMode` |

Unity 테스트는 이 프로젝트를 연 에디터를 닫고 실행합니다.

## 폴더 구조

```
Assets/Scripts/Core    게임 규칙 (Unity 비의존)
Assets/Scripts/Unity   화면, 입력, 에디터, 공유 UI
Assets/Tests           Core / Unity 테스트
Tools/CoreTests        Unity 없이 돌리는 Core 테스트 프로젝트
docs                   기획, 명세, 결정 기록, 진행 상황
.claude                권한, 훅, 스킬, 리뷰 에이전트
```

문서 안내: [docs/README.md](docs/README.md)

## 라이선스

이 저장소는 포트폴리오 열람용입니다. 코드와 게임 디자인의 무단 복제·재사용은 허용하지 않습니다([LICENSE](LICENSE)). 서드파티 에셋의 라이선스는 [ASSET_LICENSES.md](ASSET_LICENSES.md)를 보세요.
