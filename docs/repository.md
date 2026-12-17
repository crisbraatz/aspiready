# Upstream repository settings

These settings apply to [crisbraatz/aspiready](https://github.com/crisbraatz/aspiready). Review settings separately in any repository created with **Use this template**.

## Changes to main

Use a branch and a pull request. The sole maintainer can merge without a second reviewer. The active branch ruleset blocks deletion and force pushes and requires CI. GitHub deletes merged branches automatically.

The `verify` job checks the results of the plan, backend, frontend, contract, proxy, backup and security jobs. Integration tests and browser tests may be skipped only when the plan explicitly omits them. A failed or cancelled job blocks verification. Keep the required check name stable when changing CI.

## Security and delivery

GitHub scans secrets, blocks detected secrets on push and enables Dependabot alerts and security updates. Pin external Actions to full commit SHAs. Report suspected vulnerabilities through the [security policy](../SECURITY.md).

This upstream template has no production deployment. The maintainer disabled `deploy.yml` in GitHub Actions. Its source and reusable workflow remain available for adopters. Before running a copy, check its workflow settings, secrets, allowed deployment refs and reviewers. See the [deployment guide](deploy.md).

## Versions and updates

Only repository administrators may create `v*` tags. A separate ruleset blocks changes, force pushes and deletion without exceptions. The `release` environment accepts only `v*` tags. Future GitHub Releases are immutable. A new stable tag triggers the full CI suite and [release workflow](../.github/workflows/release.yml) in the upstream repository only.

1. Prepare the release on a branch. Move the approved notes from Unreleased into a single nonempty changelog section such as `## [1.2.3] - YYYY-MM-DD`. Review the notes and merge via PR.
2. After CI passes on the intended commit on `main`, push a new annotated stable tag matching that version. A PR, a push to `main` or a manual CI run cannot publish.
3. The tag run must pass the full test plan and `verify`. The publisher checks the tag, commit ancestry and changelog before creating a GitHub Release with the tagged source and matching notes. It does not publish container images or deploy a product.
4. If a transient failure occurs, confirm no release exists before rerunning the failed jobs. If the source or notes need correction, use a new version. Never move an existing tag.

Dependabot checks GitHub Actions, NuGet and the web app's npm dependencies weekly. Minor and patch updates share a group per ecosystem. Major updates stay separate.

## Preparing a stable release

Before tagging, fetch remote tags and identify the highest stable version for this
product by numeric version order. Compare it with published GitHub Releases.
Stop on discrepancies. Review the diff since that tag and explain the proposed
major (incompatible), minor (compatible feature), patch (compatible fix) or no
release decision. Ask the maintainer to confirm the version, including the first
release. Recheck the baseline before creating the tag. Use one nonempty changelog
section for the approved version. Never move an existing tag.
