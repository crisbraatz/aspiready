# Security hardening

Sources:
- https://docs.github.com/en/actions/reference/security/secure-use
- https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax
- https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets

## Checklist (from the hardening guide)

- Pin to a full-length commit SHA ("Pin references to actions to a commit SHA"); a workflow dependency lockfile is described as stronger when the repository supports one. Tags can be moved or deleted. Verify the SHA is from the original repository, not a fork.
- Default `GITHUB_TOKEN` to read-only contents; escalate per job.
- Do not store sensitive values in plaintext in workflows; mask derived values (`::add-mask::`); one secret per value because redaction relies on exact match; review logs after tests; rotate on leak and delete the log.
- Script injection: do not interpolate untrusted context (PR title, branch name) into `run:`. Put it in `env:` and use `"$VAR"` quoted.
- `pull_request_target` / `workflow_run` run with privileges; never check out untrusted PR code there; prefer `workflow_run` for privilege separation and treat its artifacts as untrusted.
- Environment secrets with required reviewers: unavailable until approval.
- OIDC instead of long-lived cloud credentials (not needed for a VPS over SSH).
- Dependabot version updates for `github-actions`; dependabot alerts do not cover SHA-pinned actions, so keep version updates on.
- CODEOWNERS on `.github/workflows` so workflow changes need approval; dependency review on PRs.
- Self-hosted runners are not ephemeral by default: not for public repositories.
- Audit third-party action source for secret exfiltration. Prefer official `actions/*`, `docker/*` and the tools' own organizations.

## Secrets facts

- Not passed to fork PR workflows (except `GITHUB_TOKEN`), nor to Dependabot-triggered workflows, nor automatically to reusable workflows.
- Cannot be used directly in `if:`; copy to job `env` and test the variable.
- Prefer env vars or stdin over command-line arguments.

## Project-specific

- Personal data never in logs, artifacts or PR comments (test reports must not contain real e-mail addresses).
- Artifacts: hidden files skipped by default on purpose; do not enable `include-hidden-files` for paths that may hold `.env` or credentials.
- gitleaks runs with `fetch-depth: 0`.
