# Onboarding Prototype Live Test

The entry test is cleanest with a newly created training character. A character already enrolled
in Transport training can also relog to test the cargo-capacity recovery.

## Entry and persistence

1. Create a new account/character and enter the training hub.
2. The closed client may open **Rookie Checklist** automatically. Confirm every legacy task is
   already checked, minimize the cosmetic panel, and do not interact with it further.
3. Confirm the ordinary interface—including Assignments, cargo, fitting, and Deploy—is available
   immediately without manually completing any stock checklist tasks.
4. Confirm **Transport training** is already active without manually accepting it. The server now
   replays the stock new-mission presentation that auto-enrollment missed before login. Record
   whether this opens Assignments, produces only a mission toast, or does neither.
5. Confirm a visible **Start of shift** server notice says to minimize Rookie Checklist, open
   Assignments, select the Mentor chat tab, and Deploy for the next terrain prompt.
   Confirm Mentor contains the longer persistent briefing even if Corporation remains the focused
   chat tab.
6. Confirm no legacy "begin tutorial" mail or tutorial-arrival Help announcement appears.
7. Close and reopen the assignment window, then relog once if practical; confirm the assignment is
   still active at the same objective.
8. In Mentor, ask `What is my current objective?` and confirm the answer reflects the active
   assignment rather than giving only generic tutorial advice.

## Playable sequence

1. Confirm the starter Arkhe is already active, then deploy. About four seconds after the server
   observes deployment, confirm a second **Terrain Windows** notice directs the player to the
   upper-right menu and explicitly says to open Landmarks and Assignments. Use that menu to open
   both panels, then double-click objective A in Landmarks.
2. Double-click objective A in Landmarks, move there, and confirm it completes.
3. Confirm both the assignment objective and Mentor explain the two-stage Item Supply interaction:
   a distant double-click may only move the Arkhe, so double-click Item Supply again after it stops.
   Confirm the SynSec container then loads into Cargo automatically without a cargo-full error. The
   onboarding Arkhe should report at least 52 cargo capacity; the override applies only to that
   robot inventory.
4. Confirm both the assignment objective and Mentor explain objective C: a distant double-click may
   only move the Arkhe; after it stops, double-click Item Delivery again, open Robot Cargo, and drag
   the SynSec container into Submit items.
5. Confirm the assignment completes, awards 10,000 NIC exactly once, and Mentor acknowledges the
   completed shift without telling the player that the starter Arkhe will be reclaimed.

## Target Acquisition sequence

> Server2 revision (2026-08-14): this sequence now verifies outbound teleport channel 328 and
> accepts both enabled definitions in bounded shooting-range presence 1560: dummy decoy and
> training Scarab. Both audited flocks now guarantee a small projectile-ammunition drop. A fresh
> assignment has seven objectives; an assignment started before this update retains its persisted
> earlier shape and should be replaced with a fresh character for this acceptance pass.

1. Confirm **Target Acquisition** appears automatically after Transport Training completes; no
   manual acceptance or relog should be necessary.
2. Confirm objective A marks the nearby teleporter at approximately `(496, 570)`. Mentor and the
   assignment should say that walking to the range is possible but teleporting is faster.
3. Reach the teleporter, activate it, and choose **Shooting Range**. Confirm only the outbound
   channel advances the teleport objective; the server contract expects channel `328`.
4. Wait for the local teleport animation, then move into the arrival marker near `(676, 414)`.
   Confirm Mentor now tells you to select a nearby training **Drone** and press `R` for the default
   primary lock. Arrival, lock, kill, and loot are now authored around the same marker center.
5. Lock one of those two range targets and confirm the lock objective advances exactly once.
   Locking a target from another presence or either target outside the marked range must not count.
6. Confirm Mentor acknowledges the lock and says that `Space` activates all fitted weapons while
   clicking the autocannon module toggles it individually. Test whichever action is most natural,
   destroy the locked target, and confirm the assignment advances to a loot objective rather than
   paying the reward or sending you back immediately.
7. Approach and open the destroyed drone's loot container. Transfer at least one stack of small
   projectile ammunition into Cargo and confirm that this server-observed transfer advances the
   assignment. Repeat this acceptance pass across both a dummy decoy and a training Scarab if
   practical; each flock is configured to drop five rounds with probability 1.
8. Return to the training terminal at approximately `(448, 602)`. Walking must work. Reusing the
   range teleporter is optional and should also leave the final walk to the terminal valid.
9. Confirm the assignment completes at the terminal, awards 15,000 NIC exactly once, and Mentor
   summarizes the select → lock → module → loot combat loop.
10. Relog once while Target Acquisition is active if practical. Its objective should persist and
   the existing range NPCs should remain available; the assignment must not depend on a temporary
   spawned target surviving the server session.

Record anything that is unclear before consulting the full assignment description. In particular,
note whether the assignment becomes visible automatically, whether objective markers are obvious,
and whether Mentor states the current objective accurately after each transition.

Do not graduate this test character yet. The client-facing training compatibility flag must be
validated against the later server-owned graduation slice before the legacy training-exit flow is
retired.

## Server evidence

Successful enrollment emits:

```text
event=field_certification_enrolled mission_id=... mission_guid=... zone_id=45 reward_fee=10000
```

Successful post-selection presentation emits:

```text
event=field_certification_presented mission_id=... mission_guid=... attempt=...
```

Successful cargo preparation emits once per starter inventory:

```text
event=starter_cargo_reserved robot_eid=... capacity=52 load=... mission_volume=50
```

Each deterministic post-objective handoff emits:

```text
event=field_certification_guidance mission_id=... mission_guid=... target_type=...
```

A content mismatch emits `event=field_certification_skipped` and a deterministic reason. It must
not prevent character creation.
