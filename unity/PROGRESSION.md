# Local progress and recovery

**AR-P07 · 20 December 2026**

Complete a solo round, return Home and open **Progress**. Match XP and credits appear automatically. Open **Daily missions** or **Milestones** to claim a bonus. The updated balance includes each claim once. Screen practice and LAN games award no local XP or credits.

| Goal | Claim frequency | Bonus credits | Automatic equipment unlock |
| --- | --- | ---: | --- |
| Finish Target Lab today | Daily | 20 | — |
| Clear two Drone Defense waves today | Daily | 25 | — |
| Finish the first Target Lab round | Once | 15 | Vesper skin |
| Clear two Drone Defense waves in total | Once | 20 | Orbit trail |
| Defeat the Guardian | Once | 30 | Nova emblem |

These bonus values are initial tuning choices. [Equipment](CONTENT.md) unlocks from saved play independently of claims. All 26 original items remain available. Equip before a match or room. There is no purchase, exchange or competitive advantage.

## How totals work

- Target Lab gives 100 XP and 10 credits for completion, plus 10 XP and one credit per hit.
- Defense and Guardian give 100 XP and 10 credits at the end of a round, plus 10 XP and one credit per defeated enemy and 50 XP and two credits per cleared stage. Cancelled rounds have no receipt.
- Level 2 requires 250 XP. Each subsequent level costs 100 more XP than the previous one. Level 20 is the cap. Total XP and credits continue to accumulate.
- Daily goals use the phone's calendar day at round completion. Claim before local midnight. A result retried after midnight retains its original day. A later dated result or claim pauses earlier daily claims until the date catches up. The clock is local and mutable. All rewards stay offline and cannot establish a verified online balance.

## Save formats

[GuestStore](Assets/PulseArena/Runtime/Rules/GuestStore.cs) imports a valid legacy guest once. The versioned profile stores a random guest ID, alias, setup state, settings and selected items. Saving flushes a temporary record before a same-directory replacement and keeps a backup. Startup checks the identity, version, sequence, bounds and checksum. If a backup or complete staged record wins recovery, the game shows a notice. Unsupported versions, conflicting identities and loss of all valid copies block play and offer retry or confirmed reset.

[ResultStore](Assets/PulseArena/Runtime/Rules/ResultStore.cs) keeps solo history in target-lab, defense and guardian folders. New results use a dated local-v2 envelope. Existing v1 results remain intact and count toward lifetime goals only. A match ID can contribute once across the three modes. [RewardLedger](Assets/PulseArena/Runtime/Rules/RewardLedger.cs) rebuilds totals from these records and local-rewards claim files. A daily claim uses a mission ID and date. A lifetime claim uses the mission ID. Completing a write and retrying after a restart cannot increment a separate balance because there is no balance file.

A complete, valid pending receipt can finish publishing at the next read. A torn pending write earns nothing. If a committed record is damaged, the game flags incomplete totals and pauses claims. Checksums detect accidental changes. Local files and device time remain under the player's control. Recovery does not reconstruct a lost match without an intact receipt.

## Privacy and reset

**Help & privacy → Copy summary** copies the alias, equipped gear, totals and bonus breakdown to the system clipboard. It excludes internal IDs and file paths. The game sends no profile or reward records to a service.

**Help & privacy → Reset data → Erase local data** removes the guest, recovery copies, solo results, claims, unlocked gear and owned preferences. Cancel and Back preserve data. A guest who stopped during setup can reset via Help on the welcome screen. Clipboard copies and unrelated files remain. When an erase is interrupted, a pending marker prevents starting a new guest until the player confirms completion. Review [host evidence and open device checks](../docs/qa/evidence/AR-P07.md) before relying on device recovery.
