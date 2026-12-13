# 0101. Commit lines up to 140 characters

Date: 2026-12-14
Status: accepted 2026-12-14
Supersedes: 0023 in part (the 100-character limit)

## Context

ADR 0023 raised the one-line commit message from 72 to 100 characters, because 72 forced
reasons to be cut short. The owner asked, in chat on 2026-12-14, for the limit to be 140. The
100 is pressed as the 72 was: of the 113 commits on `main` since 2026-09-28 that are not merges,
66 have a line of 90 characters or more, and the longest is exactly 100.

## Decision

- The `commit-msg` hook accepts one line of at most 140 characters (was 100). One line,
  English, no body, no trailers, as before.
- The rule "Commits and merges" and step 11 of `/wrap-up` say 140.

## Alternatives rejected

- **Keep 100.** The owner asked for the change.
- **The number in `process.json`.** It is the process, not a fact about the project (ADR 0028),
  and `commit-msg`, a POSIX sh script, has no JSON reader. The hook names it, as ADR 0099 has
  the hooks name the branch prefixes.

## Consequences

A commit line can carry a longer reason; tools that cut a subject short, such as a narrow
terminal, show less of it. The commits already on `main` keep their messages. Every clone gets
the new limit with the merge, with no reinstall: `install-hooks.ps1` points git at
`scripts/hooks/`, not at a copy. `GitHookTests` guards that 140 characters are accepted and 141
refused, with the limit named in the refusal.
