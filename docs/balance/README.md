# Balance

- [Faction identities](identities.md): what each side should feel like, and what its strength and weakness come from.
- [Intent against data](intent.md): where a unit's data and its purpose disagree, and what was decided.
- [Counter target](counter-target.md): who should beat whom, the reference for balance decisions, with changes to decide on. To
  try changes: [counter-target.html](counter-target.html) (open it in a browser). [Its gaps](counter-target-review.md), and what
  makes each counter work.
- [Counters](counters.md): who beats whom today, what each answer takes, and where one side has none; to look things up:
  [counters.html](counters.html) (open it in a browser).
- [Ability tricks](tricks.md): how each ability is used well, one line each; the balance bot has to find them.
- [The third faction](new-faction-brief.md): its intent, and what is reserved for it.
- [Log](log/): every balance change, one file each: what changed, and why.

## Adding to the log

```bash
dotnet run -c Release --project runner/LowAgeBalance -- log
```

It opens a page in the browser with what changed since the last entry already filled in; you add a title and why. **Save**
writes the file into `log/`, to be committed with the change. Ctrl+C stops the tool. By hand, copy
[log/_template.md](log/_template.md).

An entry isn't rewritten when a later change replaces it: the later one links to it.
