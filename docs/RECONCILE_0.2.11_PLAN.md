# ByzantineNaval reconciliation plan: one line again as 0.2.11 (ACCEPTED 2026-12-04)

Status: written by Claude (Opus 5.5, teammate naval-broker); accepted by team-lead 2026-12-04 with the fallback decision in section 3. Nothing is merged or installed by this
document. The merge happens in a separate worktree branch only after this plan is accepted. Main's working tree is
never touched by that work.

**In plain terms (2026-12-04):**
- 0.2.11 cannot run on any APIShared released today, that is 0.84.0 or older: it needs APIShared 0.85.0 or later.
- The live game stays on 0.2.9.1 until an APIShared 0.85 or later is released and installed.
- The "legacy route" case of the section-3 rule only covers 0.85 or later builds without #202. On 0.84.0 or older, 0.2.11 does not load at all.

## 1. The four lines as of 2026-12-04

| Line | Where | Version | Contents | State |
|---|---|---|---|---|
| A, main | `main` 274ca93 | 0.2.10 | 0.2.9 (28e003b, fork point). 0.2.10 multi-stop fishing voyage, Fish save v3 with v1/v2 compatibility (7ff380d, 2026-10-15, Codex). N-04b registry mutation guards and loaded-passenger rejection (b5b289d, 04b6857, 2026-10-19). N-14 legacy installer retired (84de92b). Records and evidence. The SELFTEST-OWNLAUNCH-01 launcher fix (274ca93). | 0.2.10 PROPOSED, never installed, no in-game test. |
| A', main working tree | uncommitted in `C:/…/shcde-naval-mod` | (0.2.10 base) | Sol (Codex) 2026-11-14 claim: "source-only versioned Fish save integration and WaterMap exception cleanup", twelve paths. They are `runtime/ByzantineNaval.csproj`, `README.md`, `src/{FishingController,FishingMarketPanel,FishingPlacementAction,NavalPlugin,WaterMap}.cs`, new `src/FishingSave{Adapter,State}.cs`, `tests/{FishingTests.cs,NavalOfflineTests.csproj,Program.cs}`. Plus their `ISSUES.md`/`WORK_LOG.md` rows. Offline 32,131 checks per that log. | Uncommitted, owned by Sol; not ours to commit. |
| B, live game | `claude/naval-0.2.9.1-arrow-guard` 51139a4 | 0.2.9.1 | 28e003b + N-15 ordinary arrows deal no damage to ships (ShipArrowGuard). It lacks 0.2.10 and the N-04b/N-14 work. | INSTALLED 2026-11-27, DLL 5E1CBF5A (live and rig). |
| C, broker line | `claude/naval-0.2.9.2-pcl-broker` 461af8b, then `claude/naval-0.2.9.3-callee-scope` 175c721 | 0.2.9.2-0.2.9.11 | B, plus three production changes and a set of fixture-only changes, listed below. | Staged builds only; none installed. |

Line C's production changes:
- 0.2.9.2: 0xE2610 through APIShared's PclReachabilityBroker, scope DispatcherBoolean (`src/PclBrokerRoute.cs` new, `src/ShipNativeNavigation.cs` route selection, soft `BepInDependency("APIShared_Serp")`).
- 0.2.9.3: the same transform also in DispatcherCalleeBoolean (APIShared #202).
- 0.2.9.11: test-only `-naval-reachability-census` wiring in `NavalPlugin.cs`, inert without the flag.

Line C's fixture-only changes (0.2.9.4-0.2.9.10): `src/Headless*.cs`, `test-headless.ps1` delegating to the maintained runner, offline tests and source checks.

Rig evidence for C: #202 pair run-20261204-050938 / -051517; co-install run-20261204-063038; S5 census run-20261204-064824 (FWP-COINST-01).

## 2. What conflicts

Trial merge of `main` with `claude/naval-0.2.9.3-callee-scope` in memory (`git merge-tree --write-tree`, tree a799b99, nothing written).

- Textual conflicts, all mechanical:
  - Version pins: `ByzantineNaval.csproj`, `info.json`, `src/NavalPlugin.cs` (`Version`), `tests/check_fish_market_contract.py`.
  - `CHANGELOG.md`: both sides prepend entries.
  - `tests/Program.cs`: main adds `ShipRegistryTests`, the branch adds `ShipArrowGuardTests`, `PclBrokerRouteTests` and `HeadlessObserverBindingTests`. Take the union.
  - `test-headless.ps1`: main has the 274ca93 backport of the branch's own script.
- Auto-merged:
  - `src/ShipController.cs`: main's N-04b registry guards and the branch's arrow-guard subscription.
  - `tests/NavalOfflineTests.csproj`.
- No other source file is touched by both sides. Semantic checks still needed after the merge:
  - the full offline suite, now including ShipRegistryTests and FishingTests next to the broker tests;
  - both route source checks;
  - the fixture checker.
- Line A' (Sol's uncommitted work) overlaps the same project, plugin and test-runner files. Merging under it, or fast-forwarding main under it, would collide with or sweep another session's uncommitted work. So it orders the landing (section 4).

## 3. Route policy and the release gate

- Evidence for the gate: on an APIShared broker without DispatcherCalleeBoolean (develop ed0c11c), a valid ship order on natural sea (PCL 0) gets refusal speech, and 0x195F4B stays 0 (run-20261204-050938). Real maps have natural sea, so the 0.2.9.2-style DispatcherBoolean-only route is not acceptable for players.
- Proposed rule for 0.2.11, a small production change with offline tests:
  - Broker route only when the loaded APIShared exposes PclReachabilityBroker AND `PclReachabilityScope.DispatcherCalleeBoolean`. Both registrations are then required; if the callee registration is refused, fall back as below.
  - Otherwise the 0.2.9.1 legacy route: own 0xE2610 entry detour with its prologue check, exactly as today.
  - In 0.2.11 this case only arises on APIShared 0.85 or later builds without #202, for example develop ed0c11c.
  - APIShared 0.73.4/0.84.0 cannot load 0.2.11 at all (section 4, step 7). Those users stay on 0.2.9.1.
- Known limitation of that rule: an APIShared that has the broker but not #202, combined with another broker owner such as SerpsMods Pathfinding develop. APIShared installs its 0xE2610 hook first, so Naval's prologue check fails and Naval refuses start-up ("start-up failed"; stock Catapults), instead of running with the refusal-speech regression. That combination does not co-install today either.
  - **DECIDED (team-lead, 2026-12-04): fallback allowed.**
    - When APIShared lacks DispatcherCalleeBoolean and another owner already holds the 0xE2610 broker hook, Naval registers DispatcherBoolean only (the 0.2.9.2 route). It logs a clear startup warning naming the regression: valid ship orders on natural sea can get refusal speech, because 0x195F4B stays native.
    - Reason: working ships with wrong refusal speech beat Naval refusing start-up for Pathfinding users, if APIShared 0.85.0 ships without #202.
    - Without another owner, the legacy route is used, as above.
- Install gate: no install of 0.2.11 on the live game until a released APIShared contains #202. The gate checks the release version plus scope presence, not develop. Before handing it to the author, run on that release:
  - the guarded installer with receipt, and AbiCheck;
  - the rig N1 pair and co-install run.

## 4. Merge order

1. Line A' as a branch (done 2026-12-04): the author handed Codex's work to Claude. `claude/sol-fish-save-wip` (20cf776, parent cca315b) carries Sol's work unchanged.
   - Its tree is identical to the preserve-codex snapshot `refs/preserve/shcde-naval-mod-wip-20261203` (059af68).
   - The main checkout's uncommitted files were byte-compared with it and were not touched.
   - Main's working tree keeps its uncommitted copy until step 6.
2. New worktree and branch `claude/naval-0.2.11-reconcile` from main. Merge `claude/sol-fish-save-wip`. Merge `claude/naval-0.2.9.3-callee-scope`, which contains B and 0.2.9.2. Resolve the conflicts:
   - version 0.2.11 everywhere;
   - CHANGELOG keeps both histories, with a 0.2.11 entry on top;
   - `tests/Program.cs` takes the union;
   - `test-headless.ps1` takes the branch's text, plus the SELFTEST-OWNLAUNCH-01 reference.
3. Same branch: the section-3 route rule with offline tests. `PclBrokerRouteTests` expects ed0c11c to take the legacy route and 417c523 to take the broker route with both scopes. A refused callee registration falls back.
4. Offline verification:
   - the full offline suite against APIShared 0.73.4, 0.84.0, ed0c11c and 417c523;
   - all `tests/check_*.py`;
   - a committed-source build from the merge commit (stage_from_commit, byte-identical rebuild);
   - AbiCheck against the rig (SE 2.15.0) and the live install (SE 2.14.6).
5. Rig verification, in rig turns:
   - N1 on 417c523 (expected PASS);
   - N1 on ed0c11c without SerpsMods. 0.84.0 is too old for the merged Fish saves, so this run tests the legacy route by the new rule, including no post-load refusal;
   - N1 on ed0c11c with the SerpsMods pack. This tests the fallback: the warning, DispatcherBoolean only, and Pathfinding loading;
   - the co-install run on 417c523 with the pack.
   - Install order on the rig: RcIn the 0.85 APIShared first, then the Naval bundle. Restore: Naval back to 0.2.9.1 before RcOut.
   - 0.2.10's fishing voyage has no maintained-runner scenario. The fishing fixtures are refused, so it stays unverified in game. That is recorded as a gap and author testing, not claimed.
6. Land: fast-forward main to the merge commit, only when main's working tree has no uncommitted changes in the merged paths. This is a ref update, not a sweep. Claim it in WORK_LOG first. Then tag the installed commit `naval-0.2.9.1-installed` (51139a4) and the two branch tips, before deleting their branches.
7. Install: only after the section-3 gate, through the guarded installer, with a receipt, an AbiCheck, and the author's go for that version.
   - Dependency, CORRECTED 2026-12-04 after the first build: Sol's versioned Fish saves read `VersionedSaveLoad.MissionSessionId`. That member exists in APIShared develop 0.85.0 (ed0c11c, 417c523) but not in 0.73.4 (live) or 0.84.0 (rig cohort).
   - So 0.2.11 declares `BepInDependency("APIShared_Serp", "0.85.0")`; Sol's work had said 0.54.0. Builds compile against a 0.85.0 APIShared (`stage_from_commit.py --apishared-dll`).
   - AbiCheck is BROKEN against the rig's 0.84.0 (`MISSING-METHOD get_MissionSessionId`) and PASS with 417c523 as environment.
   - The live install therefore needs an APIShared of at least 0.85.0 first. The section-3 gate (a released APIShared with #202) implies that.
   - The broker binding itself stays reflection-only.

## 5. What does not change

- On APIShared without the broker (0.84.0 and older): 0.2.11 does not run at all, because it needs 0.85.0. The installed 0.2.9.1 stays the build for those installs.
  - Within 0.2.11, the legacy route is identical to 0.2.9.1's and applies to 0.85 or later builds without #202.
- Fish data compatibility: 0.2.10 reads v1/v2 saves and writes v3. The live 0.2.9.1 saves are v2 or earlier, so they load. Sol's A' work defines the canonical versioned format and must stay authoritative where it differs.
- No upstream issue, PR or comment comes from this plan. #202's own thread continues separately.

## 6. State on 2026-12-04: PARKED until a released APIShared carries #202, or Serpens comments on #202

Branch `claude/naval-0.2.11-reconcile` (worktree `../shcde-naval-mod-reconcile`). Steps 1-5 are done; step 6 (advance main) and step 7 (install) wait.

| Version | Commit | What | Rig evidence |
|---|---|---|---|
| merge | e1154a4, f6e03bd | Sol's branch, then the broker line onto main 0.2.10 | n/a |
| 0.2.11 | 078b417 | both-scope route rule with fallback; APIShared minimum 0.85.0 (MissionSessionId) | 072046 full PASS; 072626 legacy PASS; 073226 fallback; 073843 full + pack |
| 0.2.11.1 | 096c117 | no Pathfinding load-order dependency; post-reload land-release check | 075307 (417c523 + LT 0.4.2.3 + pack): post-reload land 172 PASS; 080040: legacy (detection missed Pathfinding) |
| 0.2.11.2 | 75cce26 | Pathfinding also detected on disk; pre-reload land releases NOT-JUDGED with Pathfinding | 084619 (ed0c11c + LT 0.4.2.3 + pack): FALLBACK detected, 0 Pathfinding MOD_FAILURE, LT started, post-reload land 172 PASS; only FAILs = documented fallback cost |
| 0.2.11.3 | 873dc99 | fixture: fallback cost reported as NOTE | not built yet (next build turn) |

Findings that changed the plan:
- **APIShared minimum.** 0.2.11 needs APIShared 0.85.0 (Sol's Fish saves read `MissionSessionId`). The live game stays on 0.2.9.1 until an APIShared 0.85+ release.
- **Pathfinding's three init failures** on the rig came from the 0xD90D0 clash with Landscape themes, not from Pathfinding develop (FWP-COINST-03). Landscape themes 0.4.2.3 (framework-stack) moves Landscape themes to APIShared's TileRefresh broker.
- **Land-order concern resolved (team-lead).** With Pathfinding fully active, the pre-reload land cursor reads valid only because the fixture's painted sea shares land's PCL 1. Post-reload on natural sea it reads 172, and ships never moved onto land in any run.
- **Fallback decision stands.** It is detected without forcing load order, and its only cost is the documented post-load refusal speech.

Resume when one of these happens:
- A released APIShared contains #202: build 0.2.11.3, rerun N1 on that release with and without the pack, then do step 6 once main's working tree is clean in the merged paths, then step 7 with the author's go.
- Serpens comments on #202: answer, then reassess.
