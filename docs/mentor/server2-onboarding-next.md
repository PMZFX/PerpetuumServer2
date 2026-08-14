# Server2 Onboarding Development Handoff

## Active development target

- Client endpoint: `192.168.1.89:17700`
- Branch: `agent/server2-onboarding-next`
- Worktree: `/mnt/2tb/home-storage/Programming/Codex/Projects/Perpetuum_AI/worktrees/server2-onboarding`
- Baseline: Server2 P36.8 on .NET 8

Do not continue onboarding work in the older `worktrees/server-onboarding` checkout. Preserve the
existing scope boundaries: do not modify `Services/Autonomous/**`, migration 005, shared navigation
or market implementations, or live configuration/container data. Keep bootstrap registration
isolated in the existing mentoring/onboarding modules.

## 2026-08-14 client-test result

The Server2 cutover preserved the important behavior:

- Mentor is functional.
- A new character receives and can complete the first Transport Training delivery assignment.
- Target Acquisition starts and its reach-position objective completes.
- The combat assignment then appears stuck on objective B after a target lock and kill.

The observed lock command targeted `def_npc_dummy_decoy`, and the killed NPC was that same dummy
decoy. The authored lock and kill targets accept only `def_npc_scarab_training`. The server
therefore behaved according to the current content contract, but the assignment did not make the
distinction clear enough to a new player. Treat this as an onboarding design problem. Re-audit the
Server2 training-range definitions and implement one coherent rule that a player can understand,
preferably accepting the obvious hostile training targets at the marked range rather than relying
on a visually subtle NPC name. Keep the target zone/range bound so unrelated NPCs cannot satisfy
the certification. Add tests for every accepted and rejected target definition and for lock-to-kill
progression.

## Next mission-flow revision

Target Acquisition should teach the outbound teleporter route:

1. Objective A directs the player from the training terminal to the nearby teleporter and states
   that walking to the range is possible but the teleporter is the intended shortcut.
2. A server-verified teleport objective advances only after using the correct shooting-range
   channel.
3. The next objective establishes arrival at the range if the client/server event order requires
   a separate reach-position check.
4. The player locks and destroys a clearly identified valid training target.
5. The final objective returns to the training terminal. It should not explicitly require the
   return teleporter: recognizing and reusing the shortcut is a small mastery check, while walking
   remains valid.

Before authoring the content update, audit the Server2 zone-45 teleport units, source/destination
channels, mission event ordering, terminal mission location, and persistent range NPC definitions.
Do not copy P31 numeric IDs without verifying them against the active Server2 database. The SQL
overlay must remain schema-free, transactional, idempotent, and fail closed when its content
prerequisites differ.

## First-assignment/UI question

New-client panel defaults need a deliberate onboarding decision. The server currently marks legacy
Rookie Checklist triggers complete to unlock controls, but that does not prove that useful panels
are visible or that the server can observe a player opening them. The stock trigger list references
private storage, landmarks, radar, robot status, cargo, fitting, map, targeting, modules, character,
extensions, sparks, market, and assignments, but those values are client-persisted compatibility
state rather than authoritative mission progress.

Investigate the stock-client protocol and a fresh character's settings before choosing an
implementation:

- determine which essential panels are initially visible;
- determine whether the server can safely request specific panels to open;
- determine whether panel-open actions are reported to the server and can back persisted mission
  objectives; and
- avoid opening many panels at once, which would obscure the first useful action.

The preferred experience is a short **Start of Shift** preparation before Transport Training:
introduce Assignments, cargo/robot status, landmarks or radar, and Mentor only when each becomes
relevant. If panel opens cannot be verified server-side, use a concise deterministic Mentor
briefing plus visible mission actions instead of pretending client-only UI state is a verified
assignment objective. Preserve immediate access to all ordinary controls.

## Completion gate for the next slice

Run unit tests and deploy only to the isolated onboarding server. Human testing should then verify:

- a fresh client can find the essential panels without the legacy checklist;
- the outbound teleporter is taught, while walking remains possible;
- locking any clearly permitted marked-range target advances exactly once;
- killing that permitted target advances the next objective;
- transferring the guaranteed ammunition from either permitted target's wreck advances the loot
  objective;
- locking or killing an unrelated NPC does not count;
- returning to the terminal completes the assignment whether the player walks or independently
  reuses the teleporter; and
- Mentor describes the persisted current objective after every transition.

## 2026-08-14 implementation audit

The active isolated Server2 onboarding database was queried directly before authoring the update.
The content differs materially from assumptions that can be inferred from older baselines:

- training mission location 34 is zone 45, terminal EID 2432, at `(448.5, 601.5)`;
- the nearby outbound column is EID 2524 at `(496.5, 570.5)`;
- teleport description/channel 328 leads to column EID 2528 at `(676.5, 413.5)`;
- shooting-range presence 1560 has exactly two enabled flocks: dummy decoy definition 1473 at
  `(676, 414)` and training Scarab definition 5334 at `(713, 406)`; and
- unrelated enabled NPC presences also exist near the broader coordinate area, so position alone
  is not an adequate target allowlist.

Overlay `006_syndicate_field_certification_combat.sql` now fails closed on those prerequisites and
authors seven objectives: reach the outbound teleporter, use channel 328, establish arrival, lock a
bounded member of presence 1560, kill a bounded member of the same presence, loot guaranteed small
projectile ammunition from its wreck, and return to the training terminal. Lock and kill use one
reusable configured-NPC matcher. A configured presence is
an allowlist stronger than a single definition, while the zone/range check remains mandatory.
Quantity-only spawned mission NPCs still require mission-GUID ownership.

The fresh test character's complete `charactersettings.settingsstring` contains the replacement
tutorial trigger map and `visitedZones`, but no window or panel-layout state. Server command and
request-handler audits found no command that opens an individual stock-client panel and no
panel-open request/event. Requests such as mission-list or robot-info reads cannot prove a panel
was opened because the client may prefetch them. The server therefore cannot safely make panel
actions persisted objectives or open a controlled sequence of panels. The fallback is a concise
deterministic **Start of shift** Mentor briefing tied to the active Transport assignment and its
first server-verifiable action: Deploy and follow objective A. It introduces Assignments, Robot
status/Cargo, landmarks or radar, and Mentor without changing the legacy compatibility state or
opening several panels.

## 2026-08-14 deployment gate

The final overlay was applied twice to the isolated `perpetuumsa` database without changing the
result. Live readback confirms the seven target orders, outbound channel 328, bounded presence 1560,
and definition 1473 as the client-facing hint on both lock and kill. The presence is authoritative
for matching, so either audited member—dummy decoy 1473 or training Scarab 5334—counts only while
the authored zone/range check also succeeds. Keeping definition 1473 populated satisfies the
stock mission-target consistency/display contract without narrowing the reusable presence rule.

The complete containerized suite passes 396 tests with no failures. The isolated onboarding server
was rebuilt from this worktree and reached `Init` → `Starting` → `Online`; its fresh startup log has
no error, exception, fatal, or consistency-error entries, the container has zero restarts, and
`192.168.1.89:17700` accepts TCP connections.

Development stops here at the human-client gate. Use a newly assigned Target Acquisition mission:
mission instances started before this overlay retain their persisted earlier objective snapshot.
The fresh-client pass must also record which essential panels are visually open or closed. Server
and settings evidence can establish that individual panel opens are neither controllable nor
observable, but cannot substitute for observing the proprietary client's initial layout.

The follow-up combat pass confirmed that the teleporter-first and bounded target flow works better.
The assignment now continues after the kill: both shooting-range flocks receive a scoped guaranteed
drop of five `def_ammo_small_projectile_a` rounds, and a bounded `loot_item` objective verifies the
transfer into Cargo before enabling the return step. Post-lock guidance uses the stock-client rule:
press `Space` to activate all fitted weapons together, or click the autocannon module to toggle that
weapon individually. The kill remains the authoritative proof of weapon use.

## 2026-08-14 fresh-client usability pass

The next fresh character confirmed the server-owned mission chain is functional end to end, but
also exposed the stock client's initial discoverability problem:

- Rookie Checklist opens automatically and is complete; every ordinary control is available.
- Assignments starts closed even though Transport Training is already running.
- Corporation is the focused chat tab; Mentor exists but is not focused.
- Landmarks starts closed after Deploy, so the visible objective data is easy for a new player to
  miss.
- A distant double-click on Item Supply, Item Delivery, or a teleporter moves the Arkhe into range
  but does not perform the interaction; a second double-click after stopping is required.
- Item Supply transfers the package automatically, while Item Delivery requires opening Robot
  Cargo and dragging the package into Submit items.
- Target Acquisition completed correctly through teleport, lock, Space weapon activation, kill,
  loot, and return, including optional reuse of the return teleporter.

The newest character settings still contain only compatibility triggers and visited zones—no
window layout, selected chat tab, or minimized state. The server command table likewise has no
supported individual panel-open/focus/minimize command. The response therefore stays within the
safe protocol surface: after login it replays the stock `ZoneMissionNew` presentation that
pre-login auto-enrollment missed, sends a targeted Start-of-Shift server notice, and retains the
Mentor briefing. The notice asks the player to minimize Rookie Checklist, review Assignments,
select Mentor, and Deploy. The onboarding presentation then watches the authoritative docked state;
after it observes the first deployment into zone 45 and allows four seconds for terrain loading, it
sends a second notice naming the upper-right **Terrain Windows** menu and directing the player to
open Landmarks and Assignments. Replaying the stock notification was confirmed not to open
Assignments.

The stock red click target remains client-owned Rookie Checklist behavior. No supported server
command was found for placing that target on an individual UI control. Re-enabling
`trigger_openlandmarks` or `trigger_openmissions` would make the obsolete Checklist incomplete
again and risks restoring its control-gating behavior, so this pass deliberately leaves every
compatibility trigger complete and uses the deployment-timed notice instead.

Transport objectives now use unique server-localized instructions from overlay 007 for the second
double-click and Cargo-drag mechanics. Combat wording says **Drone**, and arrival, lock, kill, and
loot share `(676, 414)` as their authored marker center to avoid unnecessary static marker jumps.
The full suite passes 399 tests. Both overlays were applied twice. The isolated server was rebuilt
to image `sha256:1a56a3c2b7e5dfae541085fa920d96f45d87d5fa8b774c82e4ec298117b3c24e`,
reached Online at 15:35:16, has zero restarts and no startup error/exception/consistency-failure
entries, and accepts TCP connections at `192.168.1.89:17700`.
