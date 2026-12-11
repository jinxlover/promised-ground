"""Claude review of one pull request, called straight through the Claude API (the owner's API credit covers the API, not Claude Code).

Reads the pull request's diff with `gh`, asks Claude for a review against the project's rules (CLAUDE.md), and posts one comment that
ends with exactly one verdict line: "REVIEW: CLEAN" or "REVIEW: CHANGES NEEDED". The agents merge only on CLEAN (docs/TEAMWORK.md).

Environment: ANTHROPIC_API_KEY (repo secret), GH_TOKEN (the workflow's own token), PR_NUMBER, GITHUB_REPOSITORY.
"""
import os
import subprocess
import sys
from pathlib import Path

import anthropic

MODEL = "claude-opus-5-5"
MOST_DIFF_CHARS = 2_500_000  # about 600k tokens for the diff and the whole changed files together: one request, with room to answer
CLEAN, CHANGES = "REVIEW: CLEAN", "REVIEW: CHANGES NEEDED"

RULES = """You review pull requests for Promised Ground (working title Dirtside): a real-time strategy game in C# on .NET 10, drawn by our own Vulkan renderer.
The rules live in src/Dirtside.Sim, the picture in src/Dirtside, game numbers in data/. The project's CLAUDE.md (below) holds the owner's rules.

You are not the agent that wrote this change. Look for real problems only:
- crashes: null references, index and size errors, a foreach over a list its own body can change, threading races, saves and loads of new fields;
- code cut off by a `//` comment placed in the middle of a line;
- the rules (src/Dirtside.Sim) allocating every tick, or the renderer allocating per body;
- game numbers written in code instead of data/, or a number in data/battle without its settings.json line;
- breaking the owner's rulings in CLAUDE.md (no new sounds, no behaviour toggles, no superweapons or game enders, fixes only unless the owner named a feature);
- online play, the bug player or Spectate broken by the change;
- shader mistakes (bindings, push constants, division by zero, NaN, precision);
- a secret (key, token, password) added to the repository.

SPEED (the owner: "maintaining high fps (OPTIMIZATION!)"; v0.3.7 slipped in a 5 ms processor cost and 80-100 ms hitches):
- work added to every frame or every body that could be avoided, cached, or done once; allocations in a frame or a tick;
- anything that can stall a frame: waiting on a thread or the graphics card, file or network work on the main thread, spinning loops, locks;
- a new graphics pass or effect with no word on its cost, or one that costs the same zoomed out as zoomed in (close-up beauty must scale with zoom: cheap or off at wide zoom);
- texture or buffer sizes that waste video memory.

LOOKS AND THE OWNER'S OTHER RULES:
- no visual cheats: never lift, hide or fake things to look right; fix the real cause;
- originality: nothing copied from other games or shader packs (names, files, shapes); player text never names another game;
- player text is short plain labels, no explaining paragraphs;
- everything a player can make, build, fit or hold needs an icon (tools/icons/make_icons.py) in the same change; anything newly modelled needs its line in docs/design/GAME_BIBLE.md's register;
- the rules (src/Dirtside.Sim) and the picture (src/Dirtside) meet only in src/Dirtside.Sim/View.cs; the picture never decides anything about the game;
- the owner's latest words (docs/PLAN.md section 1, given below) win over older plans.

Do not comment on style, naming or taste. Do not ask for tests (the project runs one crash check per update, on purpose).

Write in short plain words; the owner isn't technical. List each real problem as `file:line`, what is wrong, and the fix.
End with exactly one of these lines on its own, as the very last line:
REVIEW: CLEAN
REVIEW: CHANGES NEEDED
Use CHANGES NEEDED only for a real problem you are sure of; write CLEAN otherwise."""


def gh(*args: str) -> str:
    return subprocess.run(["gh", *args], check=True, capture_output=True, text=True).stdout


TEXT = (".cs", ".frag", ".vert", ".comp", ".glsl", ".json", ".py", ".md", ".ts", ".yml", ".yaml", ".txt", ".csproj", ".props", ".cmd", ".ps1")


def whole_files(paths: list[str], room: int) -> str:
    """The changed text files in full, so the review sees what is around each change; data/battle/settings.json too when a game
    number file changed (every number there needs its settings line). Stops quietly at the room left; the diff itself is always sent."""
    if any(p.startswith("data/battle/") for p in paths) and "data/battle/settings.json" not in paths:
        paths = paths + ["data/battle/settings.json"]
    out, used = [], 0
    for p in paths:
        f = Path(p)
        if not f.is_file() or not p.endswith(TEXT):
            continue
        text = f.read_text(encoding="utf-8", errors="replace")
        if used + len(text) > room:
            out.append(f"===== {p}: left out (no room) =====")
            continue
        out.append(f"===== {p} =====\n{text}")
        used += len(text)
    return "\n\n".join(out) or "(no changed text files)"


def comment(pr: str, repo: str, body: str) -> None:
    subprocess.run(["gh", "pr", "comment", pr, "-R", repo, "--body-file", "-"], input=body, check=True, text=True)


def main() -> int:
    pr, repo = os.environ["PR_NUMBER"], os.environ["GITHUB_REPOSITORY"]
    view = gh("pr", "view", pr, "-R", repo, "--json", "title,body,files", "--jq", '"\\(.title)\\n\\n\\(.body)\\n\\nFiles: \\([.files[].path] | join(", "))"')
    diff = gh("pr", "diff", pr, "-R", repo)
    if len(diff) > MOST_DIFF_CHARS:
        comment(pr, repo, f"Claude review: this pull request's changes are too large to read in one review ({len(diff):,} characters). "
                          f"Split it into smaller pull requests.\n\n{CHANGES}")
        return 0
    claude_md = Path("CLAUDE.md").read_text(encoding="utf-8") if Path("CLAUDE.md").exists() else "(CLAUDE.md not found)"
    plan = Path("docs/PLAN.md").read_text(encoding="utf-8") if Path("docs/PLAN.md").exists() else ""
    latest = plan.split("\n## 2", 1)[0][:40_000]  # section 1: the owner's latest words
    context = whole_files(gh("pr", "diff", pr, "-R", repo, "--name-only").splitlines(), MOST_DIFF_CHARS - len(diff))

    client = anthropic.Anthropic()
    try:
        with client.beta.messages.stream(
            model=MODEL,
            max_tokens=32000,
            betas=["server-side-fallback-2026-07-01"],
            fallbacks="default",  # if the model declines, the API reruns the review on a fallback model in the same call
            output_config={"effort": "high"},
            system=RULES + "\n\n----- CLAUDE.md -----\n" + claude_md + "\n\n----- docs/PLAN.md section 1 -----\n" + latest,
            messages=[{"role": "user", "content": f"Pull request #{pr}:\n{view}\n\n----- The diff -----\n{diff}\n\n----- The changed files as they are now (for context) -----\n{context}"}],
        ) as stream:
            message = stream.get_final_message()
    except anthropic.APIStatusError as e:
        comment(pr, repo, f"Claude review could not run: the Claude API answered {e.status_code}: {e.message}\n\n{CHANGES}")
        print(f"API error {e.status_code}: {e.message}", file=sys.stderr)
        return 1
    except anthropic.APIConnectionError as e:
        comment(pr, repo, f"Claude review could not reach the Claude API ({e}).\n\n{CHANGES}")
        return 1

    if message.stop_reason == "refusal":
        comment(pr, repo, f"Claude review: the model declined to review this change.\n\n{CHANGES}")
        return 1
    text = "".join(block.text for block in message.content if block.type == "text").strip()
    last = text.splitlines()[-1].strip() if text else ""
    if last not in (CLEAN, CHANGES):
        text += f"\n\n(The review gave no verdict line.)\n{CHANGES}"
    comment(pr, repo, "**Claude review**\n\n" + text)
    print(f"posted; verdict: {text.splitlines()[-1]}; tokens in {message.usage.input_tokens}, out {message.usage.output_tokens}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
