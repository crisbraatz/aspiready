# Upstream repository settings

These settings apply to [crisbraatz/aspiready](https://github.com/crisbraatz/aspiready). Review settings separately in any repository created with **Use this template**.

## Changes to main

Use a branch and a pull request. The sole maintainer can merge without a second reviewer. The active branch ruleset blocks deletion and force pushes and requires CI. GitHub deletes merged branches automatically.

The `verify` job checks the results of the plan, backend, frontend, contract, proxy, backup and security jobs. Integration tests and browser tests may be skipped only when the plan explicitly omits them. A failed or cancelled job blocks verification. Keep the required check name stable when changing CI.

## Security and delivery

GitHub scans secrets, blocks detected secrets on push and enables Dependabot alerts and security updates. Pin external Actions to full commit SHAs. Report suspected vulnerabilities through the [security policy](../SECURITY.md).

This upstream template has no production deployment. The maintainer disabled `deploy.yml` in GitHub Actions. Its source and reusable workflow remain available for adopters. Before running a copy, check its workflow settings, secrets, allowed deployment refs and reviewers. See the [deployment guide](deploy.md).

## Versions and updates

Only repository administrators may create `v*` tags. A separate ruleset blocks changes, force pushes and deletion without exceptions. The `release` environment accepts only `v*` tags. Future GitHub Releases are immutable. A version tag triggers the full CI suite. Publishing a GitHub Release remains a separate step.

Dependabot checks GitHub Actions, NuGet and the web app's npm dependencies weekly. Minor and patch updates share a group per ecosystem. Major updates stay separate.
