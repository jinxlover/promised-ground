# Working from more than one PC

The owner, 11 Dec 2026: *"For future work/updates I want the work put to the git hub as a request and another agent to review it"*, *"This will allow multiple PC's to work on the project at the same time"*.

## The one home
- The code lives at **github.com/jinxlover/promised-ground**, branch **main**. It is public: the player README is the front page, releases sit beside the code.
- Every PC has its own clone. Nobody works on main directly.

## How a piece of work goes in
1. **Take a task.** Tasks are GitHub issues. Before starting, put your PC's label on the issue (`pc:upstairs`, `pc:basement`) and comment "taking this". Never start an issue that already has another PC's label.
2. **Branch from the newest main:** `git fetch origin` then `git switch -c <pc>/<short-name> origin/main` (for example `basement/night-ground`).
3. **Work as CLAUDE.md says** (build often, one crash check per update, stage only your own files, commit small).
4. **Push and open a pull request into main:** `git push -u origin HEAD`, then `gh pr create --base main --fill`. Link the issue in the body (`Fixes #12`).
5. **The review runs by itself.** `.github/workflows/claude-review.yml` has Claude read the change on GitHub and post a summary that ends with **`REVIEW: CLEAN`** or **`REVIEW: CHANGES NEEDED`**. Read it with `gh pr view --comments`.
6. **CHANGES NEEDED:** fix the real problems, push again; the review runs again. Answer a comment you disagree with in the PR, with the reason.
7. **CLEAN:** merge it yourself: `gh pr merge --merge --delete-branch`. If main moved and the PR conflicts, merge `origin/main` into your branch, build, push, and wait for the new review.

## Who does what
- **Releases only from the upstairs PC:** version number, patch notes, the play copy, the zip, the lobby deploy, the GitHub release and the owner's phone message. Other PCs never bump the version or deploy.
- **The basement PC** takes issues: fixes, checks, captures and long builds, as the owner directs.
- Both PCs follow the same `CLAUDE.md`, the same rules in `AAAGENTSLOOKHEREFIRST`, and the owner's latest words in `docs/PLAN.md` section 1.

## Files git doesn't hold
- `assets/volumes/` is made by the build tools and not in git: copy it from the shared folder (see the share's `START-HERE.txt`).
- No file over 100 MB goes into git.
- Secrets never go into git: the lobby's admin key, tokens, API keys, the phone channel.
