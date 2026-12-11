# 0100. A merge into main is a squash and a fast-forward, and main's history is never rewritten

Date: 2026-12-11
Status: accepted 2026-12-11

## Context

A task branch was merged with `git merge --no-ff`, a form `/wrap-up` gave and ADR 0026 mentions,
so that `pre-merge-commit` ran the gate (ADR 0022): a fast-forward runs no hook. `main` then held
every small commit of the branch, review fixes included, beside a merge commit. On 2026-12-11
the owner merged the branch of ADR 0099 with a command of their own, `/squash-merge`, which turns
the branch into one commit and fast-forwards `main` to it. Told that the project's rule said
`--no-ff`, they asked, in chat, for the rule to become a fast-forward with a squash, the one
thing not allowed being to rewrite `main`.

## Decision

- A merge into `main` squashes the task branch into one commit whose parent is `main`'s tip,
  with the gate green, and moves `main` onto it with `git merge --ff-only`, in the main checkout.
- When `main` has moved, it is merged into the task branch first, and conflicts are resolved
  there.
- `main`'s history is never rewritten: nothing removes or replaces a commit it holds, not even to
  undo a merge gone wrong. The squash rewrites the task branch, and nothing else is rewritten.
- The merge is still proposed and asked each time; the owner's yes covers the squash too.

## Alternatives rejected

- **`git merge --no-ff`, as before.** The branch's name and its small commits stay in the
  history. The owner chose one commit per task and a straight line.
- **`git merge --squash` on `main`.** It makes the commit on `main`, where the commit hook refuses
  the assistant's (ADR 0021) and conflicts would have to be resolved. `main` would not descend
  from the branch either, so `git branch -d` would refuse to delete it (ADR 0013).
- **`git rebase main` on the branch.** It keeps the small commits, each on a parent it was never
  gated on, and can stop on the same conflict once per commit.
- **A `reference-transaction` git hook that refuses to rewrite `main`.** Not now:
  `permissions.deny` already stops `git reset --hard` and `git push --force`, and the rule
  covers the rest. It is the escalation if a rewrite ever happens.

## Consequences

`main` gains one commit per task, gated as the very tree `main` becomes: by the hooks of that
commit, in the branch's worktree. The fast-forward itself runs no hook, and is refused when
`main` has moved in between. `pre-merge-commit` stays, for a merge of `main` into a task branch.

The small commits are on no branch after the merge, and git removes them in time; the branch's
name no longer reaches the history, so after the merge only the commit message says whether a
task was a feature, a fix or a chore (ADR 0099). The merges `main` already holds stay as they
are. No test guards any of this.
