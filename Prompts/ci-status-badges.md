# CI Status Badges for the main and dev Branches

**Date:** 2026-11-30

---

## Turn 1

### User Prompt

> Please create a status badge for the CI. You can create one for the main and one for the dev branch. Do this on a feature branch.

### Assistant Thinking

Inspected the repository: the current branch was `dev` (up to date with `origin/dev`), the remote is `CodeCameleon/PocketAdvisor`, and the only workflow is `.github/workflows/ci.yml` (name `ci`), triggered by `push` and `pull_request` on `main` and `dev`. The README has a title, a short description and a section 5 "Continuous integration".

Git could not delete its own lock files in the connected folder, so delete permission was requested for the repository folder and granted. A stale `.git/objects/maintenance.lock` left behind by an earlier `git fetch` was removed, then `feature/ci-status-badges` was created from `dev`.

A badge filtered only by branch would also count `pull_request` runs whose head branch is `dev` (the dev → main pull request), which check the merge commit rather than `dev` itself. The badges were therefore filtered with `event=push`. A short explanatory paragraph was added to section 5 of the README. Nothing was committed, as the project rules require.

### Assistant Response

I've added two CI status badges, one for `main` and one for `dev`, at the top of `README.md`. The work is on a new branch, `feature/ci-status-badges`, made from `dev`. Nothing is committed, as the project rules require, and nothing is pushed, so the badges won't show on GitHub until you commit and push.

- **Badges:** each one shows the result of the latest `ci` run for its branch. Clicking it opens the Actions page filtered to that branch.
- **Only push runs count:** both badges use `event=push`. Without that filter, GitHub would also show the run for an open `dev`→`main` pull request on the `dev` badge. That run checks the merged result, not `dev` itself, so the badge could show a status `dev` doesn't have.
- **README note:** I added a short paragraph at the start of section 5 (Continuous integration) explaining what the badges show and why pull request runs are left out.

When a newer push to `dev` cancels an older run, the badge reflects the newer run, so it doesn't get stuck on "cancelled". Git couldn't remove its own lock files in your folder, so I asked for and got delete permission there. I removed one stale `.git/objects/maintenance.lock` left by an earlier git command.

```markdown
[![CI on main](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml/badge.svg?branch=main&event=push)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush)
[![CI on dev](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml/badge.svg?branch=dev&event=push)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Adev+event%3Apush)
```

---

## Turn 2

### User Prompt

> The badge itself does not show witch brand is is for, can you add that too?

### Assistant Thinking

GitHub's documentation confirms that its workflow badge shows the GitHub logo, the workflow name and the status. It supports only the `branch` and `event` query parameters, with no custom label, so both badges would read "ci". The shields.io GitHub Actions workflow status badge reads the same workflow runs, keeps the `branch` and `event` filters, and accepts `label` and `logo` parameters. Both badges were switched to shields.io, and the README note in section 5 was extended to explain why.

### Assistant Response

The badges now show which branch they're for: they read **CI · main** and **CI · dev**, with the GitHub logo and the usual passing/failing status next to the label. Nothing is committed yet; the changes are on `feature/ci-status-badges`, and I couldn't preview the badges before pushing.

GitHub's own badge can't do this. Its left side always shows the GitHub logo and the workflow name, and the right side shows the status, so it would just say "ci" for both branches. That's why I switched both badges to shields.io, which reads the status of the same workflow runs. It still only counts push runs, and clicking a badge still opens the Actions page filtered to that branch. I also updated the note in section 5 of the README to explain why the badges come from shields.io.

```markdown
[![CI on main](https://img.shields.io/github/actions/workflow/status/CodeCameleon/PocketAdvisor/ci.yml?branch=main&event=push&label=CI%20%C2%B7%20main&logo=github)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush)
[![CI on dev](https://img.shields.io/github/actions/workflow/status/CodeCameleon/PocketAdvisor/ci.yml?branch=dev&event=push&label=CI%20%C2%B7%20dev&logo=github)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Adev+event%3Apush)
```

There are two trade-offs:
- **Short delay:** shields.io caches badges for a few minutes, so a new result can take a moment to show up.
- **Public repo only:** shields.io can only read the status if the repository is public. If PocketAdvisor is private, the badges will say "repo not found", and the only fix would be going back to GitHub's own badge without the branch label.

---

## Turn 3

### User Prompt

> Please give me a commit message based on the previous messages.

### Assistant Response

Here's a commit message in the same style as your earlier ones (past tense, full sentence):

```
Added CI status badges for the main and dev branches to the README.
```

If you want a longer body too:

```
Added CI status badges for the main and dev branches to the README.

The badges are rendered by shields.io, because GitHub's own badge always
shows the workflow name and cannot be labelled with the branch. Both only
count push runs, so a pull request from dev to main does not change the
dev badge. Section 5 of the README explains this.
```

---

## Turn 4

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/ci-status-badges.md`.
