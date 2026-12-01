# Analyzers

All rules are errors; the pipeline accepts no warnings.

## `eslint.config.js` (flat config, ESLint 10)

- Merge the file into the project's `eslint.config.js` (the `ng add angular-eslint` output is the base).
  Angular CLI's `ng lint` guidance adopts angular-eslint: https://angular.dev/tools/cli/lint
- `typescript-eslint` `strictTypeChecked` and `stylisticTypeChecked`: https://typescript-eslint.io/users/configs
  (typed linting through `projectService`: https://typescript-eslint.io/packages/parser#projectservice).
- `angular-eslint` `tsRecommended`, `templateRecommended` and `templateAccessibility`; extra rules are names from
  its `ts-all` and `template-all` sets: https://github.com/angular-eslint/angular-eslint/tree/main/packages/angular-eslint/src/configs
  and rule docs in https://github.com/angular-eslint/angular-eslint/tree/main/packages/eslint-plugin/docs/rules
  and https://github.com/angular-eslint/angular-eslint/tree/main/packages/eslint-plugin-template/docs/rules
- `asErrors` turns every inherited severity into `error`.
- Selectors: elements `app-` kebab-case, attributes `app` camelCase (https://angular.dev/style-guide#components-and-directives).
- `src/app/api/generated` is ignored because Orval owns it.
- Formatting is not linted; Prettier owns it (see `../formatter/README.md`).

## `tsconfig.strict.json`

Fragment to merge into the root `tsconfig.json`.

- `noImplicitOverride`, `noPropertyAccessFromIndexSignature`, `noImplicitReturns`, `noFallthroughCasesInSwitch`,
  `strictInjectionParameters` and `strictInputAccessModifiers` match the CLI 22.3 `tsconfig.json` template for strict workspaces:
  https://github.com/angular/angular-cli/tree/22.3.x/packages/schematics/angular/workspace/files
- `strict: true` is added explicitly. Uncertainty: the fetched CLI template did not show it; the CLI may set it
  elsewhere. Keeping it explicit is harmless.
- `strictTemplates`: https://angular.dev/reference/configs/angular-compiler-options#stricttemplates
- `extendedDiagnostics.defaultCategory: "error"` makes extended diagnostics fail the build:
  https://angular.dev/extended-diagnostics
