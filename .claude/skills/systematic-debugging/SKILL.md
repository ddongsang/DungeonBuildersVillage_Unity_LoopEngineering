---
name: systematic-debugging
description: Root-cause-first debugging procedure for DungeonBuildersVillage. Use when the user reports a bug or broken behavior ("안 돼", "버그", "에러 나", "이상해", "왜 이래", "디버깅 스킬로 봐줘"), pastes a stack trace or test failure, or when test-core.ps1 / test-unity.ps1 fails in a way that is not a trivial mechanical fix. In loop mode, use it when the same failure appears twice. Not for an obvious one-line compile fix or when the user already named the cause. Skip if the user says "스킬 없이 바로 고쳐줘".
---

# Systematic Debugging

Goal: find the root cause *before* changing code. No guess-and-patch loops.

Adapted from the FantasyManager_Unity skill (which was adapted from obra/superpowers `systematic-debugging`). Step 3 is this project's own trap list; extend it whenever a new bug class appears.

## 1. Pin down the symptom
- Exact observed vs expected behavior, and where: dotnet (`test-core.ps1`), Unity batchmode (`Logs/cli/*.log`, results XML), or Play Mode.
- Get the evidence: failing test name and message, stack trace, log excerpt. If missing, run the command and read it; do not infer.
- If dotnet passes and Unity fails (or the reverse), that gap is itself the symptom: see traps on runtime/API differences.

## 2. Reproduce
- Core logic (dungeon model, validator, solver, ledger, village): write a **failing NUnit test** in `Assets/Tests/Core/` first. Confirm it fails for the right reason before fixing. It must be pure NUnit (no Unity API).
- Unity-side (MonoBehaviour/view): write exact repro steps (scene, input, order). "Works the first time, dead the Nth time" is a strong lifecycle hint.
- Make the repro deterministic: fixed seed (`IRandom`), manual clock (`ManualClock`). A bug that only reproduces "sometimes" in Core is itself evidence of hidden non-determinism.

## 3. Check the known project traps first
Rule these in or out before forming new hypotheses:
- **Hidden non-determinism in Core**: `DateTime.*`, `System.Random`, `Guid.NewGuid()`, iteration order of `Dictionary`/`HashSet`, `GetHashCode`-based ordering, unstable sort, float accumulation. Same input must give the same output.
- **Runtime/API difference**: code compiles and passes under dotnet `net10.0` but uses an API or syntax Unity (C# 9, .NET Standard 2.1 profile) lacks, or the reverse. The csproj links Core sources with `Include="../../Assets/Scripts/Core/**/*.cs"`; a file outside that glob is not tested by dotnet.
- **Test not actually running**: new test file outside `Assets/Tests/Core/**`, wrong namespace/attribute, `[Ignore]`d; dotnet reports 0 new tests.
- **Core purity**: a `UnityEngine` reference slipped into Core (dotnet then fails to compile, Unity asmdef `noEngineReferences` errors).
- **Village/Dungeon coupling**: one side referencing the other; they may only meet through the Ledger interface.
- **Ledger conservation**: amount created or destroyed outside the Ledger; rounding that drops or invents units; negative balance paths; offline-time reward over the cap.
- **Solver**: state model missing a field from `DUNGEON_SCHEMA.md`; state-space cap or timeout returning the wrong verdict (should be `Unknown`, not `Unsolvable`); visited-set key that omits part of the state; non-deterministic expansion order.
- **Schema / validation**: unknown field, missing or wrong `schemaVersion`, limit overflow accepted or wrongly rejected; error code differs from the intended one; untrusted input reaching logic before validation.
- **`[임시]` values**: a provisional constant used inline in several places, so changing it misses one.
- **asmdef/assembly**: missing reference, test asmdef not referencing `DBV.Core`, `defineConstraints`/platform mismatch so Unity does not run the test.
- **Batchmode environment**: Editor still open (project locked), stale `Temp/UnityLockfile`, exit 198 license lapse, relative `-testResults` path, results written under `Temp/` and wiped. Detect an open Editor by executable path, never `Get-Process Unity`.
- **Unity null / lifecycle** (Unity side only): `is null` on a destroyed `UnityEngine.Object`; subscribe without matched unsubscribe; serialized field renamed without `[FormerlySerializedAs]`; MonoBehaviour not on a GameObject in the loaded scene.

## 4. Hypothesize → test one at a time
- State 1–3 ranked hypotheses with the evidence for each.
- Test the top one with the cheapest probe (read code, narrow test, temporary log). Change one thing at a time.
- If three hypotheses fail, stop and report what was ruled out. In loop mode this is the "same failure 3 times" stop: write `docs/BLOCKED.md` (cause, what was tried, decision needed). In conversation mode, ask before going wider.

## 5. Fix the root cause
- Fix the cause, not the symptom: no guard that hides it, and **never weaken, delete or skip the test to make it pass** (CLAUDE.md verifier integrity). Change an expected value only when the GDD/ECONOMY changed.
- If the fix contradicts a doc paragraph, flag it (conversation mode: tell the user; loop mode: `docs/PROPOSALS.md`). Never edit ECONOMY allowed ranges.
- Remove temporary probe logs.

## 6. Verify with evidence
- Re-run the repro test, then the full `powershell -File scripts/test-core.ps1`. Report the pass/fail counts from the output.
- If the bug involves Unity-only behavior, run `scripts/test-unity.ps1` only when no Editor has the project open; otherwise say "not run" and why. Play Mode is manual: if only Play Mode can verify, say "unverified" and give exact steps.
- Report: root cause (one sentence), fix (`file:line`), evidence (test name and command output).
- If the bug class is new and likely to recur, propose adding it to step 3, and per CLAUDE.md add a test or verifier rather than a longer warning.
