---
name: implementation-plan
description: How to run a multi-step implementation plan in The Low Age (several PRs toward one goal, e.g. a new system, a refactor, an AI or verification effort) — writing the plan doc, working through its steps, and the two required final steps: a review of the whole change for hard-coded solutions, then the clean-up that moves what lasts into the permanent docs, deletes the plan and trims the context files. Use when the user asks for a plan, when work clearly needs several PRs, and when a plan's last steps are reached.
---

# Implementation plans

## The plan

- Investigate first, then write the plan to `docs/claude/<topic>-plan.md`, linked from CLAUDE.md's doc table while it
  lives: the goal, where things stand, the options with a recommendation, the steps (each one PR, each verifiable on its
  own, always ending with the review and the clean-up below), the open questions. Agree it with the user before
  implementing; record their decisions with the date.
- Check every design against "No hard-coded solutions" (CLAUDE.md, rule 6): say what still works when only the data
  changes, and name any shortcut as one, with what it would take to replace it.
- Work through the steps in the agreed order, one PR each (a step built on an open PR branches from its pushed branch,
  `origin/<branch>`, and its PR says "Depends on #n"). Once a step's PR is open, remove its worktree (CLAUDE.md,
  Workflow), so the user can check out its commits. Keep the plan's status current in each PR: what was done, what was
  decided, bugs found along the way (fixed, or registered and listed), follow-ups, temporary files for the clean-up to
  delete.
- Everything a step learns that outlives the plan (how a system works, rules, decisions with their reason, open
  points) belongs in the permanent docs; the plan only tracks the effort.

## The step before the last: the hard-coded solutions review (always)

When every implementation step is done, one step reads the whole change (`git diff main...` over the plan's branches:
core, engine, runner, data, visual data, tests' production helpers) against "No hard-coded solutions" (CLAUDE.md, rule
6), on the merged chain or on the last open branch:

1. **Look for** content ids or numbers in code; code that looks for one particular chain of definitions; silent
   assumptions about the content's shape (an entity's size, its type, which entity a preview or an effect names, a
   fixed connector, timing or player); two pieces of data that must agree with nothing checking it; a type that only
   handles what the plan's content uses (another timing, a longer chain, another entity, another size, a buff that
   changes it).
2. **For each finding:** make it data-driven (each type contributing its part) with a test that fails on the old code,
   or, if that is too big, ask the user with both options and register the shortcut where it is named (the doc,
   rule 6). Fix the small things found on the way too (misplaced summaries, leftovers, CLAUDE.md conventions).
3. **Record it** in the plan's step: what was found and fixed, what was checked and kept (with the reason), so the
   clean-up can move the lasting rules into the docs.
4. **Verify** as any step (`/verify`; `/look-at-the-game` when what is drawn changed).

## The last step: clean up and trim (always)

When every step is done, the final PR deletes the plan and leaves the context files compact:

1. **Move what lasts** into the permanent docs (architecture.md, testing.md, gameplay-systems.md, data-pipeline.md,
   CLAUDE.md for rules, a skill for a workflow): how things work *now*, decided rules with their reason, open points and
   the next direction. Not the history: dates of steps, measurements, step logs and bug write-ups live in the commits
   and PRs.
2. **Delete the plan** and remove every reference to it: `git grep -n "<plan-file-name>"` must find nothing (docs, code
   summaries, scripts, project files, skills, CLAUDE.md, test reference strings such as `KnownIssue` references).
   Code comments never point to plans (CLAUDE.md, comments).
3. **Trim the context files** (CLAUDE.md, `docs/claude/*.md`, `.claude/skills/*/SKILL.md`), measuring before and after
   (`wc -c`) without the plan: the plan is never counted, neither before (it is deleted anyway) nor after, so the
   comparison shows what the clean-up added to or trimmed from the files that stay:
   - drop history: completed-step lists, "formerly/was/until/now" asides, dated notes that no longer guide anything;
   - drop duplication: CLAUDE.md states rules and commands briefly and points to the doc that has the details; a doc
     doesn't repeat another (link instead), nor a class summary (a type's own rules live there: say where);
   - generalize: state a mechanism once, by what it does for any content, with the feature's content as an example at
     most; drop catalogues the code already holds (e.g. the test blueprint's comments); a procedure becomes a skill
     (with a template when it needs code), so it is found by its description;
   - fix stale statements (check them against the code: "not implemented yet", "still in nodes", old names);
   - keep: rules, how-tos, commands, decisions with their reason, open questions, gotchas.
4. **Delete the temporary files and folders** the plan's steps made, inside and outside the repository: pages shown to
   the user to pick from, scratch scripts, saves, photos, logs and user data, throwaway worktrees. Steps list theirs in
   the plan as they make them, so that none is forgotten. Look at what a folder holds first: only what this work made
   goes, anything else is the user's to decide.
5. **Verify**: builds and the fast tests pass (code summaries changed), no dangling links to deleted docs, then the
   PR: what was moved where, what was deleted, the context files' size before and after (the plan left out).
