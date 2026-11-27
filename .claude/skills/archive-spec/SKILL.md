---
name: archive-spec
description: Move a finished implementation spec from docs/specs/ to docs/specs/_archive/ and fix every path reference. Conversation mode only. Triggered when the user says "아카이브", "명세 아카이브", "아카이브로 옮기자", "명세 보관", "archive the spec", or after a milestone's manual check passed and the spec is done. Uses git mv, replaces path strings in comments and docs, marks the spec as implemented, updates progress.md, and commits through the git-commit rules. Never for DUNGEON_SCHEMA.md or _TEMPLATE.md. Not for progress.md history (that is end-of-day's progress-archive.md).
---

# Archive a finished spec

Rule source: `docs/README.md` ("구현이 끝난 명세는 `specs/_archive/`로 옮긴다"). Past runs: `c4161f7` (M1~M5.1 in one go), `2cd3710` (M4.1), `6b6a30b` (M5.2). Follow the same shape.

This skill is **not** the same as end-of-day's `docs/progress-archive.md` (that only holds old progress entries).

## Preconditions (check first, stop if any fails)
1. **Conversation mode only.** A loop never archives: it needs the human's manual check. A loop records "ready to archive" in `docs/progress.md` instead.
2. The spec is a top-level file in `docs/specs/` and is **not** `DUNGEON_SCHEMA.md` or `_TEMPLATE.md` (those are permanent).
3. Implementation is done: the spec's completion conditions passed (`test-core.ps1` and, when it applies, `test-unity.ps1` EditMode/PlayMode) **and the user confirmed the manual check** (the spec's "사람 점검" item). If the user has not said the manual check passed, ask. Never infer it.
4. The working tree has no unrelated edits that would end up in this commit (`git status`). Unrelated changes stay unstaged.

## 1. Plan and show it (CLAUDE.md: show before touching more than one file)
- Find every reference: search the repo for the spec's file name, excluding `Library/`, `Logs/`, `.git/` and **`docs/progress-archive.md`** (past records stay as written).
  ```bash
  grep -rl "<spec-file-name>" . --include=*.cs --include=*.md --include=*.json | grep -v "^./Library\|^./Logs\|progress-archive.md"
  ```
  Look for the full form (`docs/specs/<name>`) and short forms (`specs/<name>`, bare `<name>`), and for anything that already says `_archive/<name>` (those are skipped).
- Report the list grouped by Core / Unity / tests / docs and how many files, then ask for the go. Say the replacement only changes path strings in comments and docs, with no code change.

## 2. Move and replace (after the go)
1. `git mv docs/specs/<name>.md docs/specs/_archive/<name>.md` (keeps history).
2. Replace `docs/specs/<name>` with `docs/specs/_archive/<name>` in the listed files. Use exact, anchored patterns so already archived paths and similar names (`m5-1-...` vs `m5-...`) are not double-replaced. Never touch `docs/progress-archive.md`. Check the diff is one-to-one per line.
3. In the archived spec, set the header status to implemented (`> 상태: 구현됨 · 마지막 업데이트: YYYY-MM-DD`) and record the implementing commit hashes (`git log --oneline` for the feature commits). Add a short "구현 상태" line if the spec has none.
4. `docs/progress.md`: remove the "manual check then archive" item from Next up, say in Current focus / Notes that the spec is archived, keep the file under 80 lines. Do **not** add a new Recently done entry just for archiving.

## 3. Verify
- Search again: no reference to the old path remains outside `progress-archive.md`.
  ```bash
  grep -rn "docs/specs/<name>" . --include=*.cs --include=*.md | grep -v "_archive\|progress-archive.md\|Library\|Logs"
  ```
- Run `powershell -File scripts/test-core.ps1` (it compiles the Core and tests). Comment-only edits in Unity files are not compiled by it. Say so, and run `test-unity.ps1` only if the user wants a compile check.
- If a check fails, fix the cause. Never hide it.

## 4. Commit (git-commit skill rules, with message approval)
- One commit, type `chore`: `chore: <Mx> 명세를 _archive로 보관`.
- Body in Korean: why (구현과 수동 점검이 끝나 보관 규칙에 따라 옮김), what (git mv로 이력 유지, N개 파일의 경로 치환, 주석 경로만 바뀜, 코드 변경 없음, progress-archive.md는 그대로, 명세 상태와 구현 커밋 해시 기록, progress.md 반영).
- Stage explicit paths. The commit touches code files (comments), so the end-of-day hook may block it: if so, run the `end-of-day` skill first, never bypass the hook.
- Never push, never offer to push.

## Never
- Archive a spec whose manual check has not passed, or one that still has open questions.
- Edit `docs/design/*` or `docs/specs/DUNGEON_SCHEMA.md` content (a path fix inside them is allowed, nothing else).
- Rewrite `docs/progress-archive.md` or `docs/decisions.md` history beyond fixing a now-dead path in `decisions.md`.
