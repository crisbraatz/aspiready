# Upstream repository settings

These settings apply to [crisbraatz/aspiready](https://github.com/crisbraatz/aspiready). Review settings separately in any repository created with **Use this template**.

## Changes to main

Use a branch and a pull request. The sole maintainer can merge without a second reviewer. The active branch ruleset blocks deletion and force pushes and requires CI. GitHub deletes merged branches automatically.

The `verify` job checks the results of the plan, backend, frontend, contract, proxy and security jobs. Integration tests and browser tests may be skipped only when the plan explicitly omits them. A failed or cancelled job blocks verification. Keep the required check name stable when changing CI.

## Security and delivery

GitHub scans secrets, blocks detected secrets on push and enables Dependabot alerts and security updates. Pin external Actions to full commit SHAs. Report suspected vulnerabilities through the [security policy](../SECURITY.md).

This upstream template has no production deployment. The maintainer disabled `deploy.yml` in GitHub Actions. Its source and reusable workflow remain available for adopters. Before running a copy, check its workflow settings, secrets, allowed deployment refs and reviewers. See the [deployment guide](deploy.md).
