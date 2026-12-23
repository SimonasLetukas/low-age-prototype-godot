---
name: implementation-plan
description: How to run a multi-step implementation plan in The Low Age (several PRs toward one goal, e.g. a new system, a refactor, an AI or verification effort) — writing the plan doc, working through its steps, and the required final step that moves what lasts into the permanent docs, deletes the plan and trims the context files. Use when the user asks for a plan, when work clearly needs several PRs, and when a plan's last step is reached.
---

# Implementation plans

## The plan

- Investigate first, then write the plan to `docs/claude/<topic>-plan.md`, linked from CLAUDE.md's doc table while it
  lives: the goal, where things stand, the options with a recommendation, the steps (each one PR, each verifiable on
  its own), the open questions. Agree it with the user before implementing; record their decisions with the date.
- Check every design against "No hard-coded solutions" (CLAUDE.md, rule 6): say what still works when only the data
  changes, and name any shortcut as one, with what it would take to replace it.
- Work through the steps in the agreed order, one PR each (a step built on an open PR branches from it, and its PR
  says "Depends on #n"). Keep the plan's status current in each PR: what was done, what was decided, bugs found along
  the way (fixed, or registered and listed), follow-ups.
- Everything a step learns that outlives the plan (how a system works, rules, decisions with their reason, open
  points) belongs in the permanent docs; the plan only tracks the effort.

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
   (`wc -c`):
   - drop history: completed-step lists, "formerly/was/until/now" asides, dated notes that no longer guide anything;
   - drop duplication: CLAUDE.md states rules and commands briefly and points to the doc that has the details; a doc
     doesn't repeat another (link instead), nor a class summary (a type's own rules live there: say where);
   - generalize: state a mechanism once, by what it does for any content, with the feature's content as an example at
     most; drop catalogues the code already holds (e.g. the test blueprint's comments); a procedure becomes a skill
     (with a template when it needs code), so it is found by its description;
   - fix stale statements (check them against the code: "not implemented yet", "still in nodes", old names);
   - keep: rules, how-tos, commands, decisions with their reason, open questions, gotchas.
4. **Verify**: builds and the fast tests pass (code summaries changed), no dangling links to deleted docs, then the
   PR: what was moved where, what was deleted, the size before and after.
