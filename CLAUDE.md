# CLAUDE.md

> Operating rules for DungeonBuildersVillage. Partly adapted from the FantasyManager_Unity project (2026-11-13). Trim what proves unnecessary; add decisions to "Architecture Decisions" as they are made.

## Project
DungeonBuildersVillage (display name: 던전 빌더들의 마을, provisional). An idle village produces resources; the player spends them to build and maintain Animal-Crossing-style room-based puzzle dungeons; other players explore those dungeons. 3D, fixed camera. Solo developer.
- The display name is provisional. **Code, folders and namespaces are fixed as `DungeonBuildersVillage`, abbreviated `DBV`. Never rename them.**
- **Engine**: Unity 6000.3.23f1, URP 17.3.0, Input System 1.20.0, Test Framework 1.6.0. C# (practically C# 9, the Unity-compatible range).
- **Source control**: Git, remote `git@github.com:ddongsang/DungeonBuildersVillage_Unity_LoopEngineering.git`, default branch `master` (same as FantasyManager_Unity). Auth uses the SSH key already configured on this PC.
- **CLAUDE.md is English-only.** Korean is fine in chat, code comments, commit message bodies and `docs/` content. If Korean text appears in CLAUDE.md, translate it on next touch.

## Read first
- `docs/README.md` document index: which doc to read for which task, folder rules (`design/` human-owned, `specs/` loop inputs)
- `docs/design/GDD.md` game design, milestones and completion conditions
- `docs/design/ECONOMY.md` resources, costs, upkeep, allowed ranges
- `docs/specs/DUNGEON_SCHEMA.md` dungeon data (JSON) schema and solver state model
- `docs/LOOPS.md` loop operating rules and `/goal` prompts
- `docs/progress.md` current progress and next steps. **Read it at session start** (create it if missing). Do not read `docs/progress-archive.md` at session start; it holds older entries and is opened only when history is needed.
- A **[임시]** tag in a document means a human has not confirmed the assumption yet. Implement it, but isolate it in constants/data so it is easy to change, and never harden it as if confirmed.

## Two working modes
This project is used in two modes. The rules differ; identify the mode first.

| | Loop mode (`/goal`, `/loop`, scheduled) | Conversation mode (interactive session) |
|---|---|---|
| Who drives | Claude, unattended | The user, step by step |
| Phase gates | None. The sensor (`test-core.ps1`) is the gate | Stop at each phase boundary for the user's review |
| Commits | Small automatic commits on a work branch, only when `test-core.ps1` passes. No push | On a work branch, only via the `git-commit` skill with message approval; then push and PR |
| Questions | Never ask. Record in `docs/BLOCKED.md` / `docs/PROPOSALS.md` / `ASSET_REQUESTS.md` and report at exit | Ask the user directly |
| Art needed | Placeholder + `ASSET_REQUESTS.md`, mark `blocked: art` | Ask the user |

### Conversation-mode rules
- **Check in at each phase. Do not chain a multi-step task to completion.** Approving a plan authorizes the approach, not unattended execution of every downstream step. After writing or updating a design/spec doc, stop and let the user read it before writing any code; continue only on an explicit GO.
- **Show a diff before applying** any change that touches more than one file.
- **Ask before modifying**: `Packages/manifest.json`, `ProjectSettings/*.asset`, any `*.asmdef`, `.gitignore`, `.gitattributes`.
- **Never run `git commit` or `git reset --hard` directly.** Commit through the `git-commit` skill (shows the message, waits for approval).
- After an approved commit, push the work branch and open or update its PR (see "Branches and pull requests"). This overrides the "never push" wording in the `git-commit` skill.
- When recommending a new Unity technology or package, present first: why it fits, benefits (learning and game value), costs/drawbacks, and fit assessment versus a custom implementation. Never just say "this is good, let's use it."
- After a significant decision (architecture, package choice, scope cut, rejected alternative), propose an ADR-lite entry for `docs/decisions.md` immediately.

### Loop-mode rules
- One `/goal` runs **at most 20 iterations**. If the same failure happens 3 times in a row, stop and write the cause, what was tried, and the decision needed to `docs/BLOCKED.md`.
- Run `test-core.ps1` at the end of every iteration. Do not move on to the next feature while it fails.
- **Commit automatically in small units (one milestone item or a coherent slice of it), only after `test-core.ps1` passes.** Never push. Message format below.
- Do not download files or add packages (NuGet/UPM) from the network. If needed, write it to `docs/PROPOSALS.md` and stop.
- The unit of work is one GDD milestone item. Do not widen the scope (see the non-goals in the GDD).
- **At the end of every loop run (finished, deadline, weekly cap, or blocked), invoke the `end-of-day` skill in loop mode before the final message.** It updates `docs/progress.md`, records drift and choices in `docs/PROPOSALS.md`, commits the docs as a separate `docs:` commit (only if `test-core.ps1` passed), and produces the exit report. Read-only loops (such as the nightly regression run) are exempt. The loop never writes `docs/decisions.md`.
- Exit report: what was done, passed verifications (command and result), remaining problems, new `ASSET_REQUESTS.md` entries, decisions the human must make, and whether `progress.md` was updated and committed.

### Loop session guard (time window and token budget)
A loop runs inside a bounded window and must not starve the user's other project (FantasyManager shares the same account limits).

**State file**: `Logs/loop/session.json` (git-ignored, survives context resets and restarts). Created when the user gives a loop instruction:
```json
{ "goal": "<the /goal text>", "startedAt": "<local ISO 8601 with offset>", "deadline": "<local ISO 8601 with offset>", "deadlineSource": "default|prompt", "weeklyCap": 70, "weeklyCapSource": "default|prompt", "model": "<model the user started the loop with>", "escalations": [], "status": "running", "iteration": 0, "stopReason": null }
```
- `status`: `running` | `stopped-deadline` | `stopped-weekly-cap` | `stopped-done` | `stopped-blocked`.
- **Default deadline = the first 05:00 (machine local time) after the instruction time** (`deadlineSource: default`). Instructed at 23:00 means next day 05:00. Instructed at 02:00 means the same day 05:00. Read the time with `Get-Date`; never assume it.
- **The `/goal` prompt may state its own deadline** (an absolute time or a duration, e.g. "deadline: 16:30"). It replaces the default (`deadlineSource: prompt`); convert it to an absolute local time with `Get-Date` and write it to `deadline`. A deadline in the prompt is the user's decision, so it is allowed to be earlier or later than 05:00. Without one, the default applies.
- **The `/goal` prompt may state its own weekly cap** (e.g. "weekly cap: 90%"). The default is **70** (`weeklyCapSource: default`). A cap stated in the prompt replaces it (`weeklyCapSource: prompt`) and is written to `weeklyCap`. A cap is the user's decision: the agent never raises it by itself, and a cap stated in chat after the loop started counts only if the user says so explicitly. Without a stated cap, 70 applies.
- **A loop normally ends because its completion conditions are met, not because of the deadline.** The `/goal` prompt states the purpose and verifiable completion conditions (format in `docs/LOOPS.md`). The deadline, the iteration cap and the weekly cap are safety limits. At the end, judge each completion condition from command output only, and list each as met or not met with its evidence in the exit report.

**Guard check** runs at the start of every iteration, and first thing after any resume (see below), before touching code:
1. Read `Logs/loop/session.json`. If `status` is not `running`, do nothing and wait for the user's instruction.
2. Now >= `deadline`: do not start a new iteration. Finish the current iteration only if it is already in progress (commit if `test-core.ps1` passes, otherwise leave the tree uncommitted and say so), set `status: stopped-deadline`, run the `end-of-day` skill in loop mode (it writes the exit report).
3. Call `get_usage`. If `Weekly · all models` `percentUsed` >= **`weeklyCap`** (70 unless the `/goal` prompt states another): stop, set `status: stopped-weekly-cap`, run the `end-of-day` skill in loop mode (budget is tight: it does only its minimal steps 1, 4 and 6). If usage cannot be read (`unavailable`/`not_applicable`/error), **stop** as well (fail-safe), set `stopReason: usage-unreadable`.
4. Otherwise continue. Increment `iteration`.

**Stop reasons and restart**
- `stopped-deadline`, `stopped-weekly-cap`, `stopped-blocked`, `stopped-done`: the loop never restarts by itself. It resumes only when the user gives a new instruction; a new instruction creates a new window (new `startedAt` and `deadline`).
- **5-hour rate limit is not a stop reason.** When the session is halted by the 5-hour limit and the app resumes it after the reset, continue the same loop, but run the guard check first. The deadline and weekly cap still apply after a resume.
- Never raise the weekly cap (default 70%) or extend the deadline by yourself. Only the user changes them, by stating them in the `/goal` prompt.
- Do not spawn subagents or extra sessions in loop mode unless the goal requires it (each one spends the shared weekly budget). The implementation review is the exception.
- Exit report additionally states: stop reason, iterations used, and the weekly usage percentage read at the last guard check.

**Model selection in loops** (decided 2026-11-13; the escalation values below are proposals the user may tune)
- **Default loop model is Sonnet 5.6.** The sensor (`test-core.ps1`) is the quality gate, so a cheaper model iterating against it is the efficient setup. Opus 5.6 costs about 2x per token and the weekly budget is shared with FantasyManager. Opus was the FantasyManager main-session model because that work was interactive design; loops are different.
- **The user chooses the loop's model when starting the `/goal`.** If the user already knows the task is judgment-dense, they start that `/goal` on Opus. This is the preferred way, because it is planned instead of discovered mid-loop. The agent does not pick milestones for Opus on its own; the GDD is still `[임시]`, so no milestone is pre-assigned to a model.
- **Escalation by the agent during a loop is allowed**, by the criteria below, and is a subagent run with a `model` override (the default mechanism: it keeps main context lean and returns to the loop model afterwards). Do not switch the main session's own model during a loop unless the user has explicitly allowed it for that run.
  - Criteria (any one): (a) determinism- or correctness-critical logic where a subtle error would be silently wrong (e.g. state-space search, conservation/invariant logic, defenses against untrusted input); (b) novel design with no existing pattern in the codebase to copy; (c) the same failure has occurred twice and `systematic-debugging` has not found the cause.
  - Not a criterion: large code volume or tedium alone. A tightly specified mechanical task stays on Sonnet.
  - **Budget tiers** (read `Weekly · all models` at the guard check):
    - below 50%: any criterion allows escalation
    - 50% to below the weekly cap (default 70%): only criterion (a) allows escalation
    - at or above the weekly cap: the loop stops (rule above), so no escalation
  - Limit: at most **3 escalations per `/goal`**. Record each one in `session.json` `escalations` (iteration, model, criterion, reason) and in the exit report.
  - If an escalation is wanted but blocked by the tiers or the limit, do not grind on it with the cheaper model. Record the task in `docs/BLOCKED.md` as "needs a stronger model" and move on, or stop the loop if nothing else is available.
- Subagent definitions default to `sonnet`; reviews run in an isolated reviewer subagent, and the same criteria decide whether a review runs on Opus.

## Architecture rules (do not break)
1. **Game rules live in `Assets/Scripts/Core`** (asmdef `DBV.Core`, `noEngineReferences: true`). No `UnityEngine`/`UnityEditor` references.
   - Inject time through `IClock` and randomness through `IRandom` (fixed seed). Never use `DateTime.Now`, `DateTime.UtcNow`, `System.Random`, `UnityEngine.Random`, or `Time.*` directly in Core.
   - Same input always gives the same result (deterministic). Simulation uses a fixed timestep.
2. **Unity-side code lives in `Assets/Scripts/Unity`** (asmdef `DBV.Unity`): MonoBehaviours, views, input, storage only. It calls Core and holds no rules.
3. **Village (`Core/Village`) and Dungeon (`Core/Dungeon`) never reference each other.** They connect only through the Ledger interface in `Core/Economy`.
4. A dungeon is data: the JSON in `docs/specs/DUNGEON_SCHEMA.md`, `schemaVersion` required. Dungeon files from outside are **untrusted input** and must be validated.
5. Every visual resource is referenced only by an `ArtManifest` ID (no direct path references).
6. Tests run in two places. `Assets/Tests/Core/*` is **pure NUnit** (no Unity API), so it runs under both dotnet and Unity. The two NUnit versions differ: for collection negation use `Has.None.EqualTo(x)`, never `Does.Not.Contain(x)` (Unity's NUnit fails to compile it for non-string items). A test that passes under dotnet is not proven to compile under Unity.
7. Purity checks (no `UnityEngine`, `DateTime.Now/UtcNow`, `System.Random` in Core) use the pattern in the milestone specs, which skips comment lines. `Select-String` has no `-Recurse`: pipe `Get-ChildItem -Recurse -Filter *.cs` into it.

## Verification commands (sensors)
| Purpose | Command | Notes |
|---|---|---|
| Fast check (always) | `powershell -File scripts/test-core.ps1` | Uses `dotnet test` (target `net10.0`, the only runtime installed on the dev PC), a few seconds |
| Unity check | `powershell -File scripts/test-unity.ps1` | Cannot run while a Unity Editor has this project open |

- **Before saying a task is done, `test-core.ps1` must pass.** Report based on the output log.
- If a command cannot be run in the environment, say "could not run it". Never claim a pass by inference.

### Unity batchmode (headless) rules
Adapted from FantasyManager_Unity, where these were validated.
- **Detect an open Editor by executable path**, not by name: `Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.ExecutablePath -like '*\Editor\Unity.exe' }`. A match whose command line contains this project's path (or whose command line cannot be read) means this project's Editor is open, so do not run; an Editor of another project (e.g. FantasyManager) does not block. `scripts/test-unity.ps1` does this check itself and exits with code 10 ("not run", not a test failure). Do NOT use `Get-Process Unity`: the Unity Hub helper (`unity.exe serve`) matches by name and gives a false positive. Do NOT gate on `Temp/UnityLockfile`: batchmode leaves a stale one.
- Never force-kill the Editor. If one is open, ask the user to close it, or to run the test in Test Runner.
- Write logs and result files under `Logs/cli/` (git-ignored, survives launches), never `Temp/` (Unity wipes it on launch). Pass an **absolute** `-testResults` path. `test-unity.ps1` writes `Logs/cli/unity-<Platform>-results.xml` and `.log`.
- `test-unity.ps1` exit codes: 0 passed, 2 tests failed, 10 not run (this project's Editor is open), 11 not run (Unity.exe not found), 198 not run (license). Codes 10, 11 and 198 are "could not run", not test failures, and do not count toward the 3-failures-in-a-row stop.
- Pass/fail signal is the process exit code plus the log line `Exiting with code N` (0 = pass). Failing test names are in the results XML (`//test-case[@result="Failed"]`), not in the log.
- Exit code 198 / `No valid Unity Editor license` means the Hub sign-in lapsed: ask the user to sign in to Hub.
- Run batchmode in the background (domain reload and import take minutes).
- Play Mode smoke testing is manual (no Unity Editor MCP exists).

## Implementation review (both modes)
- When an implementation that changes code is complete and its tests pass, run `unity-csharp-reviewer` **before reporting it done**, against the spec (or GDD milestone item) completion conditions. Docs-only changes are exempt.
- The reviewer has no shell: give it the target doc, the changed files and the diff.
- Verify each finding before acting. Fix confirmed ones and rerun the tests. In loop mode, record out-of-scope findings in `docs/PROPOSALS.md`.
- Review again only after fixing a missing item or a HIGH finding; at most 2 reviews per task.
- Loop mode: run it once the completion conditions are met, not every iteration. It is an explicit exception to "do not spawn subagents in loop mode". The model follows the escalation criteria and budget tiers.
- If the review is skipped (deadline, weekly cap, blocked), say so.
- The completion report (and the loop exit report) must state the review result: findings fixed, findings left, or "not reviewed" with the reason.

## Verifier integrity (do not cheat)
- Never delete, disable, or weaken tests (fitting expected values, swallowing exceptions). Change expected values only when GDD/ECONOMY changed, and give the reason in the commit message.
- Never edit the allowed ranges in `docs/design/ECONOMY.md`. To change them, only write a proposal to `docs/PROPOSALS.md`.
- Edit `scripts/` and `Tools/CoreTests/*.csproj` only in the M0 (harness verification) phase. After that, only when the human asks.
- When you create a new rule, create the test that guards it in the same change. If the agent repeats the same mistake, add a test/verifier, not another prompt warning.

## Art rules (important)
- Art resources are **free resources prepared by the human only**. The agent never creates images/models/audio, downloads from the internet, or adds asset store packages.
  - **Exception: UI icons** (decided 2026-12-23). The agent may draw simple flat 2D UI icons itself, as original work that does not copy any pack. Record the ones used in the game in `ASSET_LICENSES.md` as self-made. The agent may also draw simple **placeholder** UI frames (panel, button, tab, pill, bubble) in `Assets/Art/Ui/`, meant to be overwritten later by human-prepared images of the same file name. 3D models, textures, illustrations and audio stay human-only.
- If a visual resource is missing: (1) continue with a cube/capsule/solid-color/text-label **placeholder**; (2) add an entry to `ASSET_REQUESTS.md` (ID, purpose, size/format, style, priority); (3) mark only that task `blocked: art` and move on.
- If new art was added, tell the human to record its source and license in `ASSET_LICENSES.md`.
- In conversation mode, ask the user directly when art is needed. In loop mode, leave it in the file and summarize in the exit report.

## Git / Unity files
- **Commit message format**: `<type>: <summary, 50 chars, imperative, no period>`, then a blank line and a body explaining WHY. Body in Korean. Types: `feat` `fix` `refactor` `test` `docs` `content` `config` `chore`. Documentation goes in its own `docs:` commit, committed before the code commit it describes. Stage explicit paths; avoid `git add .` after the initial commit.
- Never hand-edit or delete `.meta` files; commit them together with their assets. Never touch `Library/`, `Temp/`, `Logs/`, `UserSettings/`.
- Never edit scene/prefab YAML as text. Write an Editor script or ask the human.
- Never do without explicit approval: pushing anything other than the current work branch, `--force`, `git reset --hard`, `git rebase`, tagging, deleting branches.

## Branches and pull requests (decided 2026-12-20)
- Never commit on `master`. Start each task on a branch from an up-to-date `master`, named `<type>/<short-name>` with the commit types above.
- One task, one branch, one PR: a spec and its implementation stay on the same branch (named for the implementation type, e.g. `feat/`), also when a loop implements it. Do not create a second branch just because the phase changes. Split only if the user wants the spec reviewed and merged first.
- Conversation mode: after the commit is approved, `git push -u origin <branch>`, then `gh pr create` against `master`. The PR body (Korean) says why and lists the local test results.
- Loop mode: commit on a work branch only. No push, no PR; the user decides after reading the exit report.
- **The user merges.** Never merge, approve or enable auto-merge, and never change repository settings or rulesets.
- `.github/workflows/pr-check.yml` runs `.github/pr-check/check.ps1` (Core tests, Core purity, `.meta` pairs) on every PR and comments the result. It does not compile Unity code, so run `test-unity.ps1` locally when `DBV.Unity` changes.
- `.github/workflows/ai-review.yml` posts a Claude review comment with a risk score (Sonnet 5.6, subscription token, shares the weekly budget). It is not a required check. Verify its findings before acting on them.
- Do not weaken these checks to make a PR pass (verifier integrity covers `.github/` too).

## Unity C# pitfalls (applies to `DBV.Unity`; Core must have none of these)
- Never call `GameObject.Find`, `FindObjectsByType`, `Resources.Load`, or `GetComponent` inside `Update` or hot paths. Cache in `Awake`/`Start`.
- Subscribe and unsubscribe to events in a matched lifecycle pair (`OnEnable` / `OnDisable`), always `-=` then `+=`.
- `UnityEngine.Object` null checks use `obj != null`, not `is null` / `?.` (Unity overloads `==`).
- Inspector fields are `[SerializeField] private T _field;`. When renaming a serialized field add `[FormerlySerializedAs]`.
- Avoid `async void` except top-level event handlers. Avoid per-frame allocations (LINQ, boxing, closures in hot paths).
- Naming: PascalCase for types/methods/properties/consts, camelCase for locals/params, `_camelCase` for private fields.

## Architecture decisions (decided so far)
- **Test harness**: Core tests run under dotnet `net10.0` because the dev PC has only the .NET 10 runtime (2026-11-13). Core code stays at `LangVersion 9.0`, so Unity-incompatible syntax cannot slip in; Unity tests are the final guard for API compatibility.

> One line each. Detail goes in `docs/decisions.md` (decided items only). Undecided proposals go to `docs/PROPOSALS.md`; when the human approves one, move it to `decisions.md`. In conversation mode, propose an ADR-lite entry right after a significant decision. In loop mode, never write to `decisions.md`.

## Open follow-ups for the user
- Git LFS / `.gitattributes` is not set up. Decide before binary art arrives.
- Created (ported from FantasyManager_Unity and adapted): `.claude/skills/git-commit`, `.claude/skills/systematic-debugging`, `.claude/skills/end-of-day`, `.claude/agents/unity-csharp-reviewer.md`, `.claude/settings.json` (permissions), `docs/progress.md`, `docs/decisions.md`.
- Not created yet (the loop creates them on demand): `docs/BLOCKED.md`, `docs/PROPOSALS.md`, `docs/reports/`. `docs/architecture.md` is deferred until Core/Unity modules exist.
