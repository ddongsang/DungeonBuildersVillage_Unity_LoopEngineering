---
name: git-commit
description: Stage and commit DungeonBuildersVillage changes with a well-crafted message, in conversation mode with explicit message approval. Triggered when the user says "커밋해줘", "커밋하자", "커밋", "지금까지 한 거 커밋", "백업", or similar commit phrases. In conversation mode pushes the work branch and opens a PR after approval; never pushes master. In loop mode (/goal, /loop) the loop commits on its own under the rules in CLAUDE.md, using the same message format but skipping the approval step.
---

# Git Commit Workflow

Follow the steps in order. **Push only the current work branch, after the approved commit (see CLAUDE.md "Branches and pull requests"). Never push master and never merge.** In loop mode, never push.

## Mode
- **Conversation mode** (this skill invoked by the user): show the message and wait for approval (step 6).
- **Loop mode**: commit only after `scripts/test-core.ps1` passed in this iteration; no approval step; the message must still follow steps 4-5. Never amend or rewrite earlier commits.

## 1. See what changed
```bash
git status
git diff --stat
```
Report by category:
- **Core**: `Assets/Scripts/Core/**`, `Assets/Tests/Core/**`
- **Unity**: `Assets/Scripts/Unity/**`, scenes, prefabs, materials, other assets
- **Config**: `Packages/manifest.json`, `ProjectSettings/*`, `*.asmdef`, `Tools/CoreTests/*.csproj`, `scripts/*`
- **Docs**: `docs/`, root `*.md` (including `CLAUDE.md`)
- **Project setup**: `.claude/`, `.gitignore`, `.gitattributes`

## 2. Decide commit strategy (do not ask)
- Default to ONE commit per cohesive change.
- **Documentation is always its own `docs:` commit**, committed BEFORE the code commit it describes. Never bundle docs into a code commit.
- Split further only for clearly unrelated concerns.
- Type priority (highest first, also the commit order): `docs` > `feat` > `fix` > `refactor` > `test` > `content` > `config` > `chore`. With several non-doc types in one commit, the highest-priority present type labels it.

## 3. Stage files
- Stage with **explicit paths**. Avoid `git add .` (the initial import is the only exception).
- NEVER stage `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Tools/CoreTests/bin/`, `Tools/CoreTests/obj/` (should be git-ignored; verify with `git status`).
- A new asset must be staged together with its `.meta`. Never hand-edit or delete `.meta` files.

## 4. Draft the message
```
<type>: <summary, max 50 chars, imperative, no period>

<body: WHY this change exists, not WHAT — the diff shows what>
<reference: "Implements docs/design/GDD.md M1 item ..." when applicable>

<optional footer notes>
```
Types: `feat` (gameplay/system), `fix`, `refactor`, `test`, `docs`, `content` (assets/scenes/prefabs), `config`, `chore`.

- Type prefix in English; **body in Korean**; tool notes (`Note: ...`) in English.
- If an expected value in a test changed, the body MUST state which GDD/ECONOMY change justifies it (CLAUDE.md verifier integrity).
- End with the attribution line required by the session (Co-Authored-By), when one is provided.

## 5. Footer reminders
Append when the commit touches:
- `Packages/manifest.json` → `Note: package change — let the Editor resolve/reimport`
- New or changed `*.asmdef` → `Note: verify asmdef references (compile isolation)`
- New scene that must ship → `Note: add scene to Build Settings`
- `ProjectSettings/*` → `Note: some project settings need an Editor restart`
- Many binary assets (>10) while LFS is configured → `Note: verify LFS tracking with 'git lfs ls-files'`
- `scripts/` or `Tools/CoreTests/*.csproj` outside M0 → `Note: harness change requested by the human`

## 6. Approval (conversation mode only)
ALWAYS show the proposed message(s) and wait for explicit confirmation ("좋아", "응", "OK", "ㄱㄱ", "이대로 가자") or edits. Never commit silently.

## 7. Commit
Use a heredoc for multi-line messages. If a hook fails, fix the cause; never use `--no-verify`.

## 8. After the commit
Report the hash and a one-line summary. In conversation mode, push the work branch and open or update its PR.

## Push back on these
- Messages like `update`, `fix`, `wip`, `수정`, `버그픽스`, `asdf`.
- One huge commit mixing unrelated Core + Unity + config changes.
- Non-trivial change (>20 lines or several files) with no body.
- Vague references ("the thing we discussed").
- In loop mode: a commit while `test-core.ps1` has not passed this iteration. Do not commit; record it in the exit report.

## Never do without explicit approval each time
pushing anything other than the current work branch, `--force`, `git reset --hard`, `git rebase`, tagging/releasing, deleting branches.
