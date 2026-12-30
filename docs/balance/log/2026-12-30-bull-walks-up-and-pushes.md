# The Bull walks up and pushes 2 tiles; Omen and Mortar cheaper again

**Date:** 2026-12-30 · **Game version:** v0.6.8 · **Content:** cca63c109787 to 0deaf4120994

**Why:** the Big Bad Bull is meant to push, but could only do so after a single step, so it hardly ever had a side to
push. The designer also found the jump of the [costs before](2026-12-30-roaches-besiege-omen-and-mortar-dearer.md) too
large: changes should be small unless a measurement asks for more.

**Change:**

- Big Bad Bull: Unleash the Rage can be used after any move, before only after one tile, and pushes 2 tiles instead of
  1. Whoever is stopped before that takes the 5 extra damage, also after having been pushed one tile.
- Omen: 35 Scraps and 110 Celestium. It was 45 and 150 for a few hours, 30 and 90 before that.
- Mortar: 100 Celestium. It was 120, and 60 before that.

**Expected:** the push happens where the Bull wants it, about 3.8 times a fight instead of 2.5, without making it
stronger: +0.02 ±0.12 over 40 pairs of fights in the arena (`push.json`). What should be different is how it feels to
play, and that the UEE has to mind what stands behind its units.

**Result:** open until the first playtest.
