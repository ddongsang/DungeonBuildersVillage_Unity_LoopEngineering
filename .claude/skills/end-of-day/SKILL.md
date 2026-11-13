---
name: end-of-day
description: Wrap-up procedure that keeps docs/progress.md and the decision records current at the end of a work session or loop run. Conversation mode - triggered when the user says "퇴근", "마무리", "오늘 끝", "wrap up", "지금까지 한 거 정리", "내일 이어서", "세션 종료" or similar; each step waits for the user. Loop mode - invoked by Claude itself at the end of every /goal run (finished, deadline, weekly cap, or blocked), without approval. Docs only; commits go through the git-commit rules.
---

# End-of-Day (wrap-up)

Purpose: the next session (or the next loop) starts from `docs/progress.md`, so it must be true when this one ends.

Pick the mode first:
- **Conversation mode**: a human is here. Steps need confirmation. See "Conversation mode".
- **Loop mode**: unattended (a `/goal`, `/loop` or scheduled run). Never ask a question. See "Loop mode".
- A **read-only loop** (e.g. the nightly regression run that must not change code) does not run this skill; it only writes `docs/BLOCKED.md` and `docs/reports/` as its own prompt says.

## Keeping progress.md short (both modes)

`docs/progress.md` is read at the start of every session, so its size is a recurring token cost. Every time this skill updates it, also apply these rules:
- **Recently done**: keep only the latest **7** entries. Move older entries unchanged (do not shorten them) to the END of `docs/progress-archive.md`, appending; create the file with a one-line header if it does not exist. Never delete history.
- **Next up**: remove finished items (their record is in Recently done), add new ones.
- **Blocked / Open questions**: remove resolved items. If a resolved item was a decision, check it is in `docs/decisions.md` (conversation mode: propose the entry; loop mode: note it in `docs/PROPOSALS.md`).
- **Notes for future me**: remove notes that are stale or no longer true; keep it short.
- **Size cap**: if `progress.md` is still over 80 lines afterwards, reduce Recently done to 5 entries and condense the notes.
- `docs/progress-archive.md` is never read at session start. Open it only when the history is needed.
- Stage `docs/progress-archive.md` together with `docs/progress.md` in the same `docs:` commit.

## Conversation mode

Each step requires the user's confirmation before the next one. Never batch them.

### 1. Summarize
Report concisely: tasks completed (3-5), files created or modified, decisions made, what is left unfinished.

### 2. progress.md draft
Read `docs/progress.md`, draft updates, show them, wait for approval or edits:
- **Current focus**: one line for the next session.
- **Recently done**: append a dated one-line entry.
- **Next up**: check off done items, add new ones, reorder if needed.
- **Blocked / Open questions**: add unresolved items.
- **Notes for future me**: breadcrumbs for interrupted thoughts.

### 3. decisions.md
Did the session produce a decided architectural or design choice (pattern adopted, alternative rejected, package chosen, scope cut)? If yes, propose an ADR-lite entry (`Context / Decision / Alternatives considered / Why this / Trade-offs accepted`) at the top of `docs/decisions.md`. If a proposal in `docs/PROPOSALS.md` was approved, move it to `decisions.md`. If nothing, skip and say so.

### 4. Docs vs code drift
`GDD.md`, `ECONOMY.md` and `DUNGEON_SCHEMA.md` are owned by the human. Check the code changed this session against them:
- Any place where code now leads to the opposite conclusion from a paragraph (not mere number tuning)?
- Any new rule that has no test?
- Any `[임시]` value used inline instead of isolated in a constant/data?
If drift is found, show the proposed correction and wait for approval before editing the doc. Never edit the allowed ranges in `ECONOMY.md` (propose in `PROPOSALS.md`). If none: say "no docs drift found".

### 5. Next-session pointer
One line: "When you return, read `docs/progress.md` and start from <specific task>."

### 6. Hand off
End with: "정리됐어요. 커밋하시려면 `커밋해줘`라고 말씀해주세요 (git-commit 스킬이 처리해요)." Do not suggest new work.

Never in conversation mode: run git commands (hand off to `git-commit`), modify `progress.md` before showing the draft, suggest new work.
Quick mode ("빨리 마무리"): only steps 1 and 2, mention that decisions/drift were skipped.

## Loop mode

No questions, no waiting. Do these in order, then stop.

1. **Update `docs/progress.md` directly** (it is the loop's own record): current focus, a dated "Recently done" line (what was done, which verification passed with the command and result), tick off finished "Next up" items, add new next steps, add unresolved items to "Blocked / Open questions", leave breadcrumbs under "Notes for future me". Keep the existing structure; do not delete other people's notes.
2. **Never write to `docs/decisions.md`.** A choice the loop had to make without the human goes to `docs/PROPOSALS.md` (what, why, options, what it needs from the human).
3. **Docs vs code drift** (same checks as conversation step 4): do not edit `GDD.md`, `ECONOMY.md` or `DUNGEON_SCHEMA.md`. Record each drift as a proposal in `docs/PROPOSALS.md`.
4. **Update `Logs/loop/session.json`** `status` and `stopReason` to match why the run ended (`stopped-done`, `stopped-deadline`, `stopped-weekly-cap`, `stopped-blocked`).
5. **Commit the docs** as a separate `docs:` commit following `git-commit` steps 2-5 (no approval step in loop mode). Stage explicit paths only: `docs/progress.md`, `docs/PROPOSALS.md`, `docs/BLOCKED.md`, `docs/reports/**` as they changed. Do this commit only if `scripts/test-core.ps1` passed in this run; docs-only changes after a failing run are left uncommitted and mentioned in the report. Never push.
6. **Exit report** (final message): what was done; verifications passed (command and result); remaining problems; new `ASSET_REQUESTS.md` entries; decisions the human must make; stop reason; iterations used; the weekly usage percentage read at the last guard check; and one line stating whether `progress.md` was updated and committed.

If the run is ending abruptly (deadline reached, weekly cap, repeated failure), still run steps 1-6 first. If the budget is nearly gone, do only steps 1, 4 and 6 and say that 3 and 5 were skipped.
