# 0098. Five read-only git commands run without a prompt, and the merge prompt spares merge-base

Date: 2026-12-01
Status: accepted 2026-12-01

## Context

`permissions.defaultMode` stays unset (ADR 0028), so a command outside `allow` prompts, and the
`allow` list of `.claude/settings.json` held six git commands: status, diff, log, branch, add
and commit. The assistant and its subagents often read the history and the trees of task
branches with other git commands that only read, and each of those waited for a manual
approval.

The same question was settled in DesktopPortfolioManager on 2026-11-30, in its ADR 0065, from
the Claude Code permissions page (code.claude.com/docs/en/permissions) as read that day. Every
part of a command joined by `&&`, `;` or `|` must be allowed on its own. Rules are evaluated
deny, then ask, then allow, and the first match wins. `Bash(ls*)` matches `lsof`, while
`Bash(ls *)` does not and still matches a bare `ls`. A `cd` into another folder followed by
`git` always prompts, since git there can run that folder's hooks. With the `ask` entry
`git merge*`, `git merge-base` prompts even when `allow` lists it, because `ask` is evaluated
first.

On 2026-12-01 the owner asked for the same change in this project, and for it alone: the
project's process is its own since ADR 0075, so no kit sync carries it here.

## Decision

- `allow` gets five git commands that only read, for Bash and for PowerShell: `git ls-tree`,
  `git merge-base`, `git show`, `git rev-parse` and `git worktree list`. Each is written with a
  space before its star, so it matches its own command, bare or with arguments, and no longer
  subcommand.
- The merge entry of `ask` becomes `git merge *`. It still catches `git merge` bare and with any
  argument. It no longer catches `git merge-base`, `git mergetool`, `git merge-file` or
  `git merge-tree`. Of these, only `git merge-base` is allowed; the others still prompt because
  no `allow` entry covers them. The other `ask` entries and every `deny` entry keep their form:
  no other git command name starts with push, rebase or tag.
- The assistant runs one command per call and reads files with its own tools. It never chains
  `cd` into another folder with git, which prompts whatever the lists say.

## Alternatives rejected

- **Allow `git -C *`.** A `git -C <path> push` starts with neither `git push` nor `git merge`, so
  no `ask` entry would catch it, and pushes, merges and rebases would run without a prompt.
- **Allow all of git (`git *`).** It would also allow checkout, reset, clean and the `-C` bypass
  above.
- **Add `git merge-base` to `allow` and keep `git merge*`.** `ask` is evaluated first, so
  merge-base would still prompt.
- **Set `permissions.defaultMode`.** It is a process key that stays unset (ADR 0028). The
  permission mode of a session is the owner's choice in the app.
- **Start sessions in the task worktree with the app's worktree option.** ADR 0027 rejected it.

## Consequences

Reading the history and the trees of branches no longer prompts. Every merge, push, rebase, tag
and forced branch delete still does (ADR 0013, ADR 0021). No test covers
`.claude/settings.json`; the matching rules above come from the documentation, not from a
measurement. The next session in the default mode shows whether these five commands still
prompt. Entries "Always allow" saved word for word into `settings.local.json` are the owner's
to remove: that file is local and git-ignored.
