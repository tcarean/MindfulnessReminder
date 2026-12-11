# 0099. Task branches are named feature/, fix/ or chore/ by the kind of task

Date: 2026-12-11
Status: accepted 2026-12-11
Supersedes: 0013 in part (the claude/ prefix); 0019 in part (the claude/ prefix of the branch); 0021 in part (the claude/ branches the assistant commits on); 0026 in part (the claude/ branch the main checkout refuses); 0027 in part (the end of renaming generated names); 0035 in part (the claude/ branch of a task)

## Context

Every task branch was named `claude/` plus its task (ADR 0013), and the hooks read that prefix
as the mark of a branch the assistant made (ADR 0021, ADR 0026). ADR 0013 had rejected a category
prefix, since the CHANGELOG subsection already gives the category. On 2026-12-11 the owner
asked, in chat, that from now on a branch begin with `feature/` or `fix/`, by the kind of task.
Of the fifteen task branches merged since 2026-11-11, five or six were neither (a code review,
the README, a process change). Asked about those, with `feature/` for everything that is not a
fix as the recommendation, the owner chose a third prefix, `chore/`.

## Decision

- A task branch is named `feature/` when the task adds or changes behaviour, `fix/` when it
  repairs a bug, and `chore/` for anything else: documentation, process, a refactor, a review.
  After the prefix comes the task, written as ADR 0013 says.
- `claude/` is no longer the prefix of any branch. One the desktop app named so is renamed with
  `git branch -m` before its first commit: ADR 0027 ended such renames because the app's
  worktree option stays off, which still holds, but a session that starts in an app worktree
  all the same must be able to commit.
- The worktree folder is the branch name without its prefix, as before (ADR 0019), so a task's
  name is one no other worktree has.
- `claude-commit-gate.ps1` lets the assistant's commit through only on a branch with one of the
  three prefixes.
- `pre-commit` refuses a session's commit in the main checkout on a branch with one of them,
  whoever made it, and on a `claude/` one. ADR 0026 put this guard in a git hook for the
  sessions that load none of the project's hooks; those do not know the new names either.
- The assistant commits only on the branch it created for its task, as before.

## Alternatives rejected

- **Two prefixes, `feature/` for everything that is not a fix.** Nothing to decide at the
  border, but a review or a README change would be listed as a feature.
- **Keep `claude/` for the tasks that are neither.** The old name would live on for a third of
  the branches.
- **The three words in `process.json`.** They are the process, not a fact about the project
  (ADR 0028), and `pre-commit`, a POSIX sh script, has no JSON reader. Both hooks name them.
- **Leave a branch the owner made out of the refusal in the main checkout.** ADR 0026 records
  that its guard binds the assistant and never the owner, and the old prefix kept their
  branches out of it. The hook sees only the name, so it would have to let every `feature/`,
  `fix/` and `chore/` branch through and guard nothing. Asked on 2026-12-11, the owner chose to
  keep the refusal.

## Consequences

`git branch` and the merge commits say what kind of work each branch holds. The prefix no
longer says who made the branch. On a `feature/`, `fix/` or `chore/` branch the owner made by
hand, a session's commit is stopped by the rule "Commits and merges" alone in a worktree, and
by `pre-commit` in the main checkout. There the refusal reaches what the owner asks a session
to merge or commits from a shell that sets CLAUDECODE, as it did not before; their commits
from any other shell are not touched, nor is a branch they name otherwise. A branch the desktop
app names by itself, `claude/` plus generated words, is refused by both hooks, which say how to
rename it. The branches already merged keep their names in the history.

`HookTests` guards the three prefixes the commit gate accepts, the names it refuses, `claude/`
now among them, and the rename it proposes; `GitHookTests` guards the refusal in the main
checkout for each prefix and for `claude/`, the worktree folder it proposes, and that any other
branch is let through. The case of `HookTests` that expected `feature/claude-x` to be refused
is gone, since this decision reverses it.
