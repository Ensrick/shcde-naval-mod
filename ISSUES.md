# Naval backlog

Same columns and state words as ../shcde-byzantine-mod/ISSUES.md (open, staged, QA, accepted,
later, moot). A compile, a loaded plugin or a rendered ship does not establish gameplay; an item is
accepted only when the author confirms it in game. Seeded 2026-10-04 from the tracking table in
docs/NAVAL_IMPLEMENTATION_PLAN.md and the gate table in docs/COASTAL_STRUCTURES_AND_FISH.md; those
tables stay as they are until their owner points them here. Row owner: the session that edits the row.

| ID | Issue | State and acceptance |
|---|---|---|
| N-01 | Native ship orders and reliable movement | **accepted** for movement (0.1.6 native suite PASS; author 2026-10-03: "All seems to work!"). Mixed-domain orders and indefinite patrol remain open. |
| N-02 | Sea-only terrain policy and valid start and destination checks | **QA**: the 0.1.6 suite passes real-sea sailing and land and river rejection. |
| N-03 | Large hull clearance, turning, ship reservations | **QA**: 69-cell hull, swept collision and distinct destinations pass the suite; heavy-traffic recovery open; new art needs clearance review. |
| N-04 | Passenger lifecycle and native spatial registration | **open**; required before trusting transport. |
| N-05 | Capacity, UI, saves, sinking and recovery | **open**; required for transport QA at the intended scale. |
| N-06 | Isolated naval targeting, damage and attacks | **later**; after N-01 to N-05, tested without replacing native troops. |
| N-07 | One complete AI crossing | **later**; same orders as the player; explicit naval map profile first. |
| N-08a | Coastal dock placement, ownership and berth geometry | **STAGED audit-only 0.2.5, open native proof**: 7x7 land/sea split, 69-cell berth and one full-hull exit step pass offline in four directions. The opt-in native probe from `c8bdf39` is staged but not installed or run; game and install lock are held by another session. Native Dock type 109 forces neutral ownership at creation; placement, correction, selection and save/load remain unverified. |
| N-08b | Dock and undock, ship production queue | **PROPOSED ledger, open integration**: one paid order per stable Dock global ID; blocked berth/failure retains it, save/load does not repay, cancellation/capture refunds once. Offline checks pass. Native adapter, actual docking/undocking, purchase UI and in-game save/load remain open after N-08a. |
| N-08c | One-slot faction shipyard and original workshop art | **PROPOSED**: Cog for Crusader, Dromon for exact Byzantine Lord, Arabic warship for Arabic/Bedouin. Offline faction/berth checks and visual round 1 exist; carrier, public exact-identity bridge from the concurrently edited preview plugin, panel, purchase, art/footprint reconciliation, install and author QA remain open. See `docs/SHIPYARD_ONE_SLOT.md`. |
| N-09 | Downloaded vessel model, bigger graphics, deck crew | **blocked on licence**: the Dromon download has no recorded licence (CREDITS.md). Preserve the download; art after movement and footprint requirements settle. |
| N-10 | Multiplayer synchronisation | **later**; an explicit unsupported-state guard is required meanwhile. |
| N-11 | Fishing Wharf and autonomous fishing boats | **INSTALLED 0.2.6, author visual QA pending** after FAILED live review of 0.2.1/ABI-migrated 0.2.1.1. The south-coast access regression is green offline; the 0.2.6 windowless fixture wrote PASS for paid Wharf placement, crew trips, two Fish deliveries and save/load. The old test runner timed out after that PASS and is now corrected separately. Actual Keep access, visible walking and shoreline behavior remain open until the author checks them. See `docs/incidents/2026-10-08_FISHING_WHARF_ACCESS.md` and `docs/incidents/2026-10-09_FISHING_TEST_COMPLETION.md`. Hunter Hut shore art and net-casting remain placeholders. |
| N-12 | Fish as a distinct food | **INSTALLED 0.2.6, author QA pending**: owner-aware saved stock, loss on Granary destruction/capture, and read-only Fish icons/counts on the native Granary food report and Trading Food overview. The native fixture wrote PASS for two Fish deliveries and save/load; the old launcher timed out after PASS and has been corrected separately. The new UI needs author visual QA. Fish remains non-edible and non-tradable in a separate 100-per-Granary ledger. The native Granary's `r_MaxGoodStackAmount` was zero, so capacity requires a different rule. Real fifth-food consumption/rations/variety, trade, AI and visual Fish piles remain open. No meat alias; see `docs/incidents/2026-10-09_FISHING_TEST_COMPLETION.md`. |
| N-13 | Acceptance evidence is git-ignored (runtime/test-output) | **open**: copy the accepted run's result, trace, receipt and plugin hash into docs/evidence/<run>/ so PASS claims can be read from any clone (audit hygiene-16). |
| N-14 | Version and changelog per install; install only from a commit | **open**: adopt CONVENTIONS.md section 4 (audit ai-method-07, hygiene-05). |
| N-15 | Ship arrow targeting and damage | **open**: author requests ships be invulnerable to archer arrows and untargetable by archers where feasible; scope other projectiles explicitly. See `docs/CLAUDE_HANDOFF_2026-10-05.md`. |
| N-16 | Fishing boat timber color and moving bow foam | **open**: author finds current hull too grey; verify eight runtime facings, warm its timber, add movement-only bow foam, review at game scale. See `docs/CLAUDE_HANDOFF_2026-10-05.md`. |
