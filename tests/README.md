# Checks: one at a time

The owner's rule (8 December 2026): there is no standing set of checks.

- Each update gets **one** check, written **after everything is joined** (never per track or per builder), that asks one thing: **does this change make the game crash** (or hang, or corrupt a save)?
- Once it shows the change does not crash the game, the check is **deleted**.
- The next change gets a new one, deleted the same way.
- Whether things work the way they should is the owner's to find by playing.

Put the check in `tests/Dirtside.Tests` (it sees the game and the rules, internals included). Run it with
`python tools/run.py --max 3 -- dotnet test tests/Dirtside.Tests -c Release`, then delete it before committing the change.
