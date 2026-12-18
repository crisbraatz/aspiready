# Contributing to Aspiready

Aspiready is a template for invitation-only, multi-tenant applications. Keep changes useful across products. For a new capability, open a [feature request](https://github.com/crisbraatz/aspiready-b2b/issues/new/choose) explaining which applications would use it.

Read the [code of conduct](CODE_OF_CONDUCT.md). Report security issues [privately](SECURITY.md).

## Work locally

1. Follow the [setup instructions](README.md#prerequisites) and enable the Git hooks.
2. Create a branch from the latest `main`. Use a fork if you do not have write access.
3. Add regression tests for behavior changes. For tenant data, cover access by a member of a different organization. For UI changes, check English, Brazilian Portuguese and Spanish, keyboard navigation and both themes.
4. Run the affected tier from the repository root with the local test stack available.

```sh
node scripts/test-tiers.mjs affected --base main
```

If you are already on a branch with a local `main` that is behind upstream, fetch upstream and pass the current base ref. Review the test plan before relying on a limited run.

## Submit a pull request

Explain the problem, the impact on existing adopters and how you tested it. Use synthetic data in logs and screenshots. Wait for the required CI checks. The maintainer can merge without another reviewer.

The upstream repository distributes source code. Its deployment workflow is disabled in GitHub. Before enabling deployments in your own repository, review the [deployment guide](docs/deploy.md) and set your own environment protections.
