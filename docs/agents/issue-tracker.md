<!-- PLAN-01 T02：2026-11-16 納入版控。 -->

# Issue tracker: GitHub

Issues and specs for this repo live as GitHub issues in `yungtang20/judicial1` (private). Use the `gh` CLI for all operations.

## Conventions

- **Create an issue**: `gh issue create --title "..." --body "..."`. Use a heredoc for multi-line bodies.
- **Read an issue**: `gh issue view <number> --json number,title,body,labels,comments`.
- **List issues**: `gh issue list --state open --json number,title,body,labels,comments`.
- **Blocking**: GitHub native issue dependencies where `gh` supports them (`gh issue create --blocked-by <n>,<n>`, `gh` 2.94+). Otherwise fall back to a `Blocked by: #<n>` line at the top of the child body. A ticket is unblocked when every blocker is closed.
- **Comment on an issue**: `gh issue comment <number> --body "..."`.
- **Apply / remove labels**: `gh issue edit <number> --add-label "..."`.
- **Close**: comment the outcome, then `gh issue close <number>`.

## Pull requests as a triage surface

**PRs as a request surface: no.**

## When a skill says "publish to the issue tracker"

Create a GitHub issue. Specs carry the `ready-for-agent` label; tickets are agent-grabbable by construction and carry `ready-for-agent` too.

## When a skill says "fetch the relevant ticket"

`gh issue view <number> --json number,title,body,labels,comments`.

## Local-only material

Derivative Taiwan adaptation of the vendored upstream skill library (`Legal-Skills-Chinese-main/`, CC BY-NC-ND 4.0) must not be pushed to this or any other remote until the licence path is decided (see `docs/adr/0002`). The pack lives at `Legal-Skills-Taiwan/` and is excluded via `.git/info/exclude`. Ticket and spec text (this repo's own words) is not affected.
