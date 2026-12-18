# Upgrading from upstream

Aspiready is a template repository (`https://github.com/crisbraatz/aspiready-b2b`). Once you create your product repository from it, you own your copy and choose which upstream security patches, dependency bumps, or foundation improvements to pull in.

## Add the upstream remote and fetch releases

Add the upstream repository once as a read-only remote and fetch its tags:

```bash
git remote add upstream https://github.com/crisbraatz/aspiready-b2b.git
git fetch upstream --tags
```

Inspect what changed between releases before bringing anything in:

```bash
git log v1.0.0..v1.0.1 --oneline
git diff v1.0.0..v1.0.1 --stat
```

Read the upstream [`CHANGELOG.md`](../CHANGELOG.md) and GitHub Release notes for breaking changes, configuration additions, or migration notes.

## Choosing between `git cherry-pick` and `git merge`

Repositories created via GitHub's **Use this template** button start with a fresh single-commit history that does not share ancestors with `crisbraatz/aspiready-b2b`.

- **`git cherry-pick` (recommended for most adopters)**: best when pulling targeted security fixes, bug fixes, or selected foundation improvements — and the expected workflow once your product has diverged or been renamed.

  ```bash
  git checkout -b chore/upstream-v1.0.1
  git cherry-pick <commit-sha>
  ```

  Alternatively, generate a patch from an upstream tag range and apply it with three-way conflict markers:

  ```bash
  git diff v1.0.0..v1.0.1 -- src/Aspiready.Api/Infrastructure/ | git apply -3
  ```

- **`git merge`**: practical only if you kept upstream commit history (for example, by cloning/forking rather than **Use this template**) and have not run `rename.cs`. If you started from **Use this template** and still want to merge an upstream tag, Git requires `--allow-unrelated-histories` on the first merge and will report conflicts on every file you customized; cherry-picking or applying scoped diffs is usually much cleaner.

## Effect of running `rename.cs`

Running `dotnet run rename.cs "<Your Product>"` renames the solution file, project folders, `.csproj` files, C# namespaces, `brand/` files, backup script, cookies, storage keys, and container images across the repository.

Be aware of the trade-off:

- Automatic `git merge` against `upstream` will produce widespread rename and content conflicts because nearly every path and namespace differs from `Aspiready`/`aspiready`.
- After renaming, plan to pull upstream changes by **cherry-picking or applying targeted patches** rather than running full-branch merges:
  - Raise Git's rename-detection limit and pass `-X find-renames` when cherry-picking individual commits:

    ```bash
    git -c merge.renameLimit=5000 cherry-pick -X find-renames=50 <commit-sha>
    ```

  - For larger patches, export `git diff v1.0.0..v1.0.1` (or `git show <commit-sha>`), translate `Aspiready` / `aspiready` paths and identifiers to your product's `PascalCase` and `kebab-case` names, and apply the patch to a branch for review.

## Resolving common conflicts cleanly

Avoid hand-merging generated files and lockfiles — regenerate them from their sources instead:

| Files | How to resolve |
|---|---|
| `**/packages.lock.json` | Resolve `Directory.Packages.props` and `.csproj` files first, then run `dotnet restore --force-evaluate` to regenerate all NuGet lockfiles cleanly. |
| `src/web/package-lock.json` | Resolve `src/web/package.json` first, then run `npm install` inside `src/web`. |
| `src/Aspiready.Api/openapi/*.json` and `src/web/src/app/api/generated/**` | Never merge generated contract files by hand. After resolving backend and frontend code conflicts, run `dotnet build src/Aspiready.Api` followed by `npm run api:generate` in `src/web`. |
| `src/web/src/app/core/brand/product-name.generated.ts` and `src/web/src/index.html` | Keep your `product.json` and run `npm run brand:sync` in `src/web`. |
| EF Core `*ModelSnapshot.cs` files | Keep both your existing migrations and any new upstream migrations intact. If two parallel migrations touch the same `DbContext` model snapshot, check the combined model and add a small reconciliation migration if needed rather than editing applied migrations. |

## Database migrations

- **Never edit or delete already-applied migrations** in `src/Aspiready.Core/Infrastructure/Persistence/PlatformDatabase/Migrations` or `OrganizationDatabase/Migrations`. Every deployed `platform` and `org_*` database records applied migration IDs in `__EFMigrationsHistory`, so history must remain append-only.
- **Upgrading from a pre-`v1.0.0` checkout**: `v1.0.0` squashed the development migrations into single `Initial` migrations (`20261217231705_Initial` for `PlatformDbContext` and `20261217231713_Initial` for `OrganizationDbContext`). If your local development environment has an older PostgreSQL volume from before `v1.0.0`, remove that volume before starting the stack so `bootstrap` applies the squashed `Initial` migrations cleanly:

  ```bash
  # Inspect existing volumes and remove the Aspire PostgreSQL data volume
  podman volume ls   # or: docker volume ls
  podman volume rm <postgres-volume-name>   # or: docker volume rm <postgres-volume-name>
  ```

  For the E2E Compose stack, `npm run e2e:stack:down` (from `src/web`) already removes its containers and volumes.

## Verify after upgrading

Before merging an upgrade branch:

1. Check brand sync and contract drift:

   ```bash
   dotnet build src/Aspiready.Api/Aspiready.Api.csproj
   ```

   From `src/web`:

   ```bash
   npm run brand:check
   npm run api:generate
   ```

2. Run the test suite:

   ```bash
   node scripts/test-tiers.mjs affected
   ```

   For framework, database, or security upgrades, run the full tier (`node scripts/test-tiers.mjs full`) or trigger the `ci` workflow manually with `tier: full`.

## Upstream repository guard in `ci.yml` and `release.yml`

Both `.github/workflows/ci.yml` (the `release` job) and `.github/workflows/release.yml` (the `publish` job) include a repository guard:

```yaml
github.repository == 'crisbraatz/aspiready-b2b'
```

This prevents pushing a `v*` tag in your repository from unexpectedly failing on missing release environment settings or publishing template-style releases by accident.

If you want to use the same tag-triggered GitHub Release workflow for your own repository:

1. Replace `crisbraatz/aspiready-b2b` with `<your-org>/<your-repo>` in both `.github/workflows/ci.yml` and `.github/workflows/release.yml`.
2. Create a GitHub Environment named `release` scoped to `v*` tags (see [Upstream repository settings](repository.md#versions-and-updates) for the ruleset pattern).
3. Maintain [`CHANGELOG.md`](../CHANGELOG.md) with a single non-empty `## [X.Y.Z] - YYYY-MM-DD` section matching each stable `vX.Y.Z` tag you push.
