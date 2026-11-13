# LOOPS — 루프 운영 규칙과 프롬프트

> Claude Code 명령 문법(`/goal`, `/loop`, `/schedule`)은 버전에 따라 다를 수 있으니, 처음 쓸 때 `/help`나 공식 문서로 확인한다.

## 원칙
1. 검증이 먼저다: 센서(`scripts/test-core.ps1`)가 통과하지 않으면 완료가 아니다.
2. 루프는 작은 마일스톤 항목 하나에 건다.
3. 상한을 둔다: 반복 최대 20회, 동일 실패 3연속이면 중단 → `docs/BLOCKED.md`.
4. 아침 점검: 종료 보고, `docs/BLOCKED.md`, `ASSET_REQUESTS.md`, `docs/PROPOSALS.md`를 확인한다.
5. 같은 실수가 반복되면 프롬프트를 늘리지 말고 **테스트/검증기를 추가**한다.
6. 루프가 끝나면(완료/마감/한도/막힘 모두) `end-of-day` 스킬을 루프 모드로 실행한다: `docs/progress.md` 갱신, 어긋남과 선택 사항은 `docs/PROPOSALS.md`, `docs:` 커밋, 종료 보고. 읽기 전용 루프(야간 회귀)는 제외. 아침 점검 때 종료 보고의 "progress.md 갱신/커밋 여부" 한 줄을 확인한다.

## 루프 종류와 쓰임
| 종류 | 쓰임 |
|---|---|
| 목표 기반(`/goal`) | M1 직렬화/검증, M2 솔버, M3 경제 등 완료 조건이 테스트로 정해지는 구현 |
| 시간 기반(`/loop`, 스케줄) | 야간 회귀 테스트, 경제 시뮬레이터 리포트 |
| 턴 기반(대화) | 카메라/연출/재미 판단, 아트 선택 등 사람의 감각이 필요한 일 |

## 시작 전 체크
- Unity Editor가 이 프로젝트를 열고 있지 않은가(Unity 배치 테스트용)
- `git status`가 깨끗한가(git 저장소가 아니면 `git init` 후 첫 커밋)
- `dotnet --version`이 동작하는가(`scripts/test-core.ps1`용, 이 PC는 .NET 10, 테스트 타깃은 `net10.0`)

## 프롬프트 모음

### M0 하네스 검증
```
/goal M0 하네스를 검증한다. 완료 조건: (1) powershell -File scripts/test-core.ps1 이 통과한다, (2) scripts/test-unity.ps1 이 통과하거나, 실행 불가면 그 사유를 docs/BLOCKED.md에 적는다, (3) Assets/Scripts/Core 와 Assets/Tests/Core 의 asmdef가 Unity에서 컴파일된다(Unity 로그로 확인). 하네스(csproj, scripts)의 오류는 이 작업에서만 고칠 수 있다. CLAUDE.md의 루프 운영 규칙을 따른다. 종료 시 end-of-day 스킬을 루프 모드로 실행한다.
```

### M1 던전 코어
```
/goal docs/GDD.md 의 M1 완료 조건을 만족시킨다. docs/DUNGEON_SCHEMA.md 의 모델, 직렬화, Validator를 Assets/Scripts/Core/Dungeon 에 구현하고, 정상/비정상 샘플 파일 테스트를 Assets/Tests/Core 에 작성한다. 각 규칙은 테스트로 보호한다. 완료 조건: test-core.ps1 통과, 비정상 샘플이 각각 의도한 오류 코드를 낸다. 종료 시 end-of-day 스킬을 루프 모드로 실행한다.
```

### M2 솔버
```
/goal M2를 구현한다. docs/DUNGEON_SCHEMA.md §3 의 솔버와 샘플 던전 모음(해결 가능 5+, 불가능 5+, 사유 라벨)을 만든다. 완료 조건: test-core.ps1 통과, 샘플 판정 100% 일치, 상태 상한 초과 시 Unknown 반환 테스트, 결정성 테스트. 종료 시 end-of-day 스킬을 루프 모드로 실행한다.
```

### M3 경제 (참고: 의존 순서 M1 → M3 가능)
```
/goal docs/ECONOMY.md 의 불변식과 허용 범위를 만족하는 Ledger, 최소 마을, 던전 비용/유지비, 경제 시뮬레이터를 구현한다. 마을과 던전은 Ledger 인터페이스로만 연결한다. 허용 범위 수치는 수정하지 않는다. 완료 조건: test-core.ps1 통과, 불변식 테스트 전부 통과, 시뮬레이터 리포트가 허용 범위 안. 종료 시 end-of-day 스킬을 루프 모드로 실행한다.
```

### 야간 회귀 (M2 이후)
```
/loop 매일 새벽에 test-core.ps1 을 실행하고, 실패하면 원인을 docs/BLOCKED.md 에 요약하되 코드를 수정하지 않는다. 경제 시뮬레이터 리포트를 docs/reports/ 에 날짜별로 저장한다.
```

## 권한 설정
- 권한 규칙은 `.claude/settings.json`에 적용되어 있다(allow/ask/deny). 변경 이력과 이유는 `docs/decisions.md`의 권한 설정 항목을 본다.
- 무인 루프에는 비용/시간 상한을 반드시 둔다(마감 시각, 주간 70%). `CLAUDE.md`의 "Loop session guard"를 본다.
