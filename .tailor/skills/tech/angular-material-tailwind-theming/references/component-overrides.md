# Component overrides

Source: https://material.angular.dev/guide/theming (section "Customizing Tokens") and each component's Styling tab.

## API

Each component exposes `mat.<component>-overrides($map)`. Keys are the component token names without the `--mat-<component>-` prefix. The mixin validates spelling and keeps working if tokens are renamed or moved in later versions. Official example:

```scss
@use '@angular/material' as mat;
html {
  @include mat.card-overrides((
    elevated-container-color: red,
    elevated-container-shape: 32px,
    title-text-size: 2rem,
  ));
}
```

System-level: `mat.theme-overrides((primary-container: #84ffff))`, or `$overrides` on `mat.theme`.

## Scoping

Include the mixin inside a selector to scope it (the docs do this for `theme-overrides` inside `html { .example { ... } }`). Same applies to component overrides **[scoping of component overrides by selector is not shown explicitly in the guide; verify]**. Use a class on a wrapper in your own template for local variants.

## Project examples

```scss
html {
  @include mat.card-overrides((
    elevated-container-shape: var(--mat-sys-corner-large),   // 16px
    outlined-container-shape: var(--mat-sys-corner-large),
  ));
}
```
Token names above follow the Card docs example (`elevated-container-shape`); `outlined-container-shape` is **[unverified, check the Card Styling tab]**. Thin border over shadow: prefer the outlined card variant (`<mat-card appearance="outlined">`) and set its outline color token, rather than adding Tailwind `border` classes to the host.

## Rules

- Allowed: overrides mixins, system variables via `mat.theme`/`mat.theme-overrides`, your own components using `var(--mat-sys-*)`.
- Not supported (docs): overriding component CSS outside theming APIs; Material DOM and CSS classes are private and may change. So: no `::ng-deep`, no `.mat-mdc-*` selectors, no `!important`.
- Find token names on the component page, Styling tab. If a needed token does not exist, change your design or wrap the component; do not reach into its DOM.
- Do not set `--mat-<component>-*` variables by hand; use the mixin.

## Applying theme to your own components

```scss
.stat-card {
  background: var(--mat-sys-surface);
  color: var(--mat-sys-on-surface);
  border: 1px solid var(--mat-sys-outline-variant);
  border-radius: var(--mat-sys-corner-large);
  font: var(--mat-sys-body-medium);
}
```
Or the Tailwind equivalent with the aliases from tailwind-coexistence.md.
