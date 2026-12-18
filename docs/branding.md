# Branding and renaming

Aspiready keeps product naming, logos, and visual tokens in dedicated files so you can rebrand the template cleanly without hunting through every layer of the codebase.

## Single-source product name (`product.json`)

The product name lives in [`product.json`](../product.json) at the repository root:

```json
{
  "name": "aspiready"
}
```

Validation rules enforced identically on the backend (`ProductIdentity.FromName` in `src/Aspiready.Core/Common/Branding/ProductIdentity.cs`) and frontend (`src/web/scripts/sync-brand.mjs`):

- Must start with an ASCII letter (`A-Z` or `a-z`).
- May contain only ASCII letters, digits, spaces, hyphens (`-`), and underscores (`_`).
- Leading/trailing spaces are trimmed and consecutive spaces are collapsed.

From that single value, Aspiready derives seven casing variants. Using `"Acme Portal"` as an example:

| Variant | Example (`"Acme Portal"`) | Where it is used |
|---|---|---|
| `display` | `Acme Portal` | Browser `<title>` in `src/web/src/index.html`, route page titles, UI copy, `BrandLogo` `alt` text, `BrandMark` `aria-label`, all localized e-mails (`en`, `pt-BR`, `es`), default TOTP authenticator issuer (`Totp:Issuer`), and default SMTP sender name (`Smtp:FromName`) |
| `lower` | `acme portal` | Lowercase display string (`ProductIdentity.Lower`, `PRODUCT_NAME.lower`) |
| `UPPER` | `ACME PORTAL` | Uppercase display string (`ProductIdentity.Upper`, `PRODUCT_NAME.upper`) |
| `Title` | `Acme Portal` | Word-capitalized display string (`ProductIdentity.Title`, `PRODUCT_NAME.title`) |
| `snake_case` | `acme_portal` | Shell helper variable prefixes (such as restore variables in the backup script), `ProductIdentity.SnakeCase`, `PRODUCT_NAME.snakeCase` |
| `kebab-case` | `acme-portal` | Brand asset filenames (`brand/<kebab>-logo-light.svg`, `brand/<kebab>-logo-dark.svg`), cookies (`__Host-<kebab>-session`, `__Host-<kebab>-antiforgery`, `__Host-<kebab>-passkey-state`, `__Host-<kebab>-invitation`, `__Host-<kebab>-sign-in`, `__Host-<kebab>-recovery`), browser storage keys (`<kebab>-appearance`, `<kebab>-sidebar`, `<kebab>-organization`, `<kebab>.invitation.name`), container images (`<kebab>-api`, `<kebab>-worker`, `<kebab>-proxy`, `<kebab>-backup`), backup CLI (`<kebab>-backup`), default storage bucket, and local development e-mail domains (`no-reply@<kebab>.localhost`, `support@<kebab>.localhost`) |
| `PascalCase` | `AcmePortal` | `.NET` solution (`<Pascal>.slnx`), project directories and `.csproj` files (`src/<Pascal>.Api`, `src/<Pascal>.Core`, `src/<Pascal>.Worker`, `src/<Pascal>.AppHost`, `tests/<Pascal>.Tests`), C# namespaces, and the generated OpenAPI document (`<Pascal>.Api.json`) |

### How each stack reads `product.json`

- **Backend**: `src/Aspiready.Core/Aspiready.Core.csproj` embeds `../../product.json` as the assembly resource `ProductIdentity.json`, loaded once through `ProductIdentity.Current`.
- **Frontend**: `npm run brand:sync` in `src/web` reads `../../product.json`, writes `src/web/src/app/core/brand/product-name.generated.ts`, updates the `<title>` element in `src/web/src/index.html`, and stages the logo SVGs into `src/web/.brand/`.

If you change only the display capitalization in `product.json` without changing identifiers, run `npm run brand:sync` in `src/web` and rebuild the backend. To rename the entire template for a new product, use the one-time [rename script](#one-time-adoption-rename-script) below.

## Logos, favicons, and the sidebar mark

### Single-place logos in `brand/`

All source brand assets live in [`brand/`](../brand/):

- `<kebab>-logo-light.svg` — full horizontal logo shown on light backgrounds.
- `<kebab>-logo-dark.svg` — full horizontal logo shown on dark backgrounds.
- Supporting raster and icon exports (`<kebab>-icon-light.svg`, `<kebab>-icon-dark.svg`, `<kebab>-icon-light.png`, `<kebab>-icon-dark.png`, `<kebab>-logo-light.png`, `<kebab>-logo-dark.png`, and `<kebab>.png`) for social previews, documentation, and external tools.

The Angular app renders the full logo through `BrandLogo` (`src/web/src/app/shared/brand-logo/brand-logo.ts`), which switches between `brand/logo-light.svg` and `brand/logo-dark.svg` using the active appearance.

### Build staging and drift check

From `src/web`:

```bash
npm run brand:sync   # writes product-name.generated.ts, updates index.html, copies SVGs to src/web/.brand/
npm run brand:check  # verifies product-name.generated.ts, index.html, and logo SVGs match product.json
```

- `brand:sync` runs automatically through the `prestart`, `prebuild`, `prewatch`, and `pretest` npm hooks in `src/web/package.json`.
- `src/web/angular.json` copies `src/web/.brand/*.svg` to `brand/` in the compiled browser output (`src/web/.brand/` is gitignored).
- `src/proxy/Dockerfile` copies `product.json` and `brand/` into the Node build stage before running `npm run build -- --localize`, so published proxy images always bundle the current logos.
- CI runs `npm run brand:check` in the `frontend` job and fails if `product-name.generated.ts` or `src/index.html` is out of sync with `product.json` or if either required logo SVG is missing.

### Browser icons and collapsed-sidebar `BrandMark`

Three artwork files are replaced directly with your own mark:

| File | Purpose |
|---|---|
| `src/web/public/favicon.svg` | Browser tab favicon referenced by `src/web/src/index.html` |
| `src/web/public/apple-touch-icon.png` | iOS/macOS home-screen touch icon referenced by `src/web/src/index.html` |
| `src/web/src/app/shared/brand-mark/brand-mark.html` | Inline SVG icon shown in the collapsed desktop sidebar (`app-brand-mark`). Uses `fill-on-surface` and `fill-primary` classes so it adapts to light and dark themes automatically |

## Colors, typography, and Material 3 theme tokens

The web application combines Angular Material 3 system variables with Tailwind CSS v4 tokens.

| File | What it controls |
|---|---|
| `src/web/src/styles/_theme-colors.scss` | Material 3 tonal palettes (`primary`, `secondary`, `tertiary`, `neutral`, `neutral-variant`, `error`), generated with `ng generate @angular/material:theme-color` from primary `#7118D6` and secondary `#4A2393` |
| `src/web/src/styles/theme.scss` | Configures `color-scheme: light dark`, `mat.theme(...)` typography (`Plus Jakarta Sans Variable`), `mat.theme-overrides(...)` using CSS `light-dark(...)` for light/dark brand surfaces and contrast pairs, focus indicators (`mat.strong-focus-indicators`), and component corner radii/elevation overrides (buttons, form fields, chips, menus, cards, sidenav, dialogs, bottom sheets) |
| `src/web/src/styles.css` | Imports `@fontsource-variable/plus-jakarta-sans/wght.css`, `@fontsource-variable/jetbrains-mono/wght.css`, and Tailwind CSS; maps `--mat-sys-*` Material variables into Tailwind `@theme inline` tokens (`--color-primary`, `--color-surface`, `--color-surface-container`, `--color-on-surface`, `--color-muted`, `--color-outline`, `--color-outline-variant`, `--color-error`, `--color-success`), `--font-sans`, `--font-mono`, corner radii (`--radius-control`, `--radius-popover`, `--radius-card`, `--radius-dialog`), shadows, and motion durations/easings |

To adopt your own palette and fonts:

1. Regenerate `src/web/src/styles/_theme-colors.scss` with `npx ng generate @angular/material:theme-color` (from `src/web`) using your primary and secondary hex colors, or update the palettes directly.
2. Adjust the `light-dark(...)` overrides in `src/web/src/styles/theme.scss` and the `--color-success` / shadow tokens in `src/web/src/styles.css` so light and dark themes keep WCAG 2.2 AA contrast.
3. If you change fonts, replace the `@fontsource-variable/*` packages in `src/web/package.json`, update the imports and font family names in `src/web/src/styles.css` and `src/web/src/styles/theme.scss`, and update the font license asset entries in `src/web/angular.json`.
4. Verify contrast and layout with the frontend unit tests and E2E accessibility sweep (`node scripts/test-tiers.mjs affected`).

## One-time adoption rename script

Run the cross-platform .NET file-based rename script **once** from the repository root immediately after creating your repository from the template:

```bash
dotnet run rename.cs "Acme Portal"
```

### What `rename.cs` changes

- Rewrites `product.json` with your display name and derives all seven casing variants.
- Renames the `.slnx` solution, all `src/` and `tests/` project directories and `.csproj` files, C# namespaces, and code references.
- Renames `brand/` asset filenames and replaces the wordmark text inside `brand/*.svg`.
- Renames the backup CLI script (`src/backup/scripts/<kebab>-backup`), container image names, cookie names, browser storage keys, default storage bucket, default SMTP sender name, and local development e-mail addresses.
- Leaves repository governance and upstream reference files intact (`LICENSE`, `CHANGELOG.md`, `SECURITY.md`, `CONTRIBUTING.md`, `SUPPORT.md`, `ACCESSIBILITY.md`, `CODE_OF_CONDUCT.md`, `docs/repository.md`, `.github/ISSUE_TEMPLATE/**`, and `crisbraatz/aspiready-b2b` upstream repository guards).

### Automatic verification and self-cleanup

After rewriting files, `rename.cs` runs the full local verification sequence:

1. `npm run brand:sync` (in `src/web`)
2. `dotnet restore <Solution>.slnx --force-evaluate` (updates NuGet lockfiles)
3. `dotnet build src/<Pascal>.Api/<Pascal>.Api.csproj -c Release --no-restore` (regenerates the OpenAPI document)
4. `npm run api:generate` (regenerates the Angular Orval client)
5. `dotnet format` and `npx prettier --write .`, followed by `dotnet format --verify-no-changes`
6. `node scripts/test-tiers.mjs fast`

- **On success**: `rename.cs` deletes itself, deletes `scripts/verify-rename.mjs`, removes the rename section from `README.md`, and removes the `rename` job from `.github/workflows/ci.yml`.
- **On failure**: `rename.cs`, its `README.md` section, and its CI check are preserved, and the script prints the failing step and output so you can resolve the cause and retry.

### Why run it right after template creation

Run `rename.cs` as your first commit before adding features or branches. Renaming touches project paths, namespaces, and lockfiles across the repository; running it once on a clean tree avoids merge conflicts in your own feature branches. For how renaming affects pulling future upstream fixes from `crisbraatz/aspiready-b2b`, see [Upgrading from upstream](upgrading.md#effect-of-running-renamecs).
