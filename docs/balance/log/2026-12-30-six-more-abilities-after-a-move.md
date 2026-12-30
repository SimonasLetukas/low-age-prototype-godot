# Six more abilities can be used after any move

**Date:** 2026-12-30 · **Game version:** v0.6.8 · **Content:** 1c24318090cb to f45aaef0fb21

**Why:** after the Bull's push the designer went through all abilities of the action phase. Some are meant for arriving,
and a player who walks up to use one should be able to; others are meant to cost the walk (the list with the reasons:
[plan](../../claude/balance-plan.md), "What may follow a move").

**Change:** Leadership (Hawk), Operate (Engineer), Infiltration (Camou), Fanatic Detonation (Gorger), Rendition (Omen) and
Corrosive Spit (Roach, with its research) can be used after any move, before only after one tile.

**Expected:** more use at the same strength: −0.03 ±0.07 over 64 pairs of fights in the arena (`after-moves.json`). Uses a
fight: Leadership 1.9 instead of 0.2, Rendition 0.5 instead of 0.1, Corrosive Spit 2.5 instead of 0.6. A Mummy against two
Horriors did worse with it (−0.31 ±0.26); the bot may spit where biting is better. Operate and Infiltration weren't in
these fights (Infiltration: watch list, B9). To watch: the Roach's spit now reaches 14 tiles, and does 14 to anything Mechanical, which all UEE
structures are.

**Result:** open until the first playtest.
