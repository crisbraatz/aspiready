# Formatter

`.editorconfig` and `.prettierrc` are byte-identical to the Angular CLI 22.3 workspace templates:
https://github.com/angular/angular-cli/tree/22.3.x/packages/schematics/angular/workspace/files

- Changing either file requires explicit authorization from the user.
- Prettier 3.10 runs with `prettier --check .` in CI and in the local gate. It uses `printWidth`, `singleQuote`
  and the `angular` parser for `*.html` (https://prettier.io/docs/options, https://prettier.io/docs/configuration).
- ESLint never checks formatting; Prettier alone owns it.

## Generated code (`src/app/api/generated`)

Orval can format its own output through its `prettier` output option (https://orval.dev/reference/configuration/output).
If that option is enabled in the Orval config, no `.prettierignore` entry is needed and `--check` passes.
Uncertainty: this was not verified against the Orval version pinned by the project. If `prettier --check`
fails on generated files, either enable that option or add `src/app/api/generated` to `.prettierignore`
(with user authorization, because it is a formatter change).
