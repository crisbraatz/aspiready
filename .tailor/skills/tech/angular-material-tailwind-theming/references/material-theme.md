# Material theme: mat.theme, palettes, system variables

Source: https://material.angular.dev/guide/theming (guide text read from the official repository: https://github.com/angular/components/blob/main/guides/theming.md) and the palette schematic README.

## mat.theme

`@include mat.theme($map, $overrides: ())` emits CSS variables on the selector it is included in. Target `html` for app-wide effect. Keys:

- `color`: a palette (primary, secondary, tertiary all derive from it) or a map `(primary: ..., tertiary: ..., theme-type: color-scheme | light | dark)`.
- `typography`: a font family string, or a map `(plain-family, brand-family, bold-weight, medium-weight, regular-weight)`. Plain family is body text, brand family is headings and titles. Defaults without a map: weights 700/500/400.
- `density`: integer 0 to -5. Each step shrinks affected sizes by 4px. Does not apply to pop-up or task contexts such as the date picker. Negative density can reduce accessibility.

Prebuilt palettes: red, green, blue, yellow, cyan, magenta, orange, chartreuse, spring-green, azure, violet, rose (`mat.$violet-palette`, ...). `mat.theme` can be included several times (for example a context-specific theme on `.my-container`).

`mat.system-classes()` emits utility classes (`mat-bg-surface`, `mat-text-on-surface`, `mat-font-body-lg`, `mat-corner-sm`, `mat-border`...). With Tailwind in the project prefer Tailwind aliases to these (single mechanism), so skip `system-classes` unless needed.

## Custom palette from brand colors (official approach)

```bash
ng generate @angular/material:theme-color
```
Options: required `primaryColor`; optional `secondaryColor`, `tertiaryColor`, `neutralColor`, `neutralVariantColor`, `errorColor`, `includeHighContrast` (default false), `directory`, `isScss` (default true, Sass recommended). Uses Material Color Utilities and aims for accessible contrast. Non-interactive form (flag names are the option names above; CLI kebab-case flags are the Angular CLI convention **[unverified, run `ng generate @angular/material:theme-color --help`]**):

```bash
ng generate @angular/material:theme-color --primary-color=#7118D6 --secondary-color=#4A2393 --directory=src/styles
```

Output `_theme-colors.scss` exports `$primary-palette` and `$tertiary-palette` (the docs name only these two; secondary seed influences the generated palettes **[how a secondary seed is exposed is not documented; check the file]**). With `includeHighContrast`, a `high-contrast-overrides(light|dark|color-scheme)` mixin is generated:

```scss
@use './theme-colors' as brand;
html {
  color-scheme: light dark;
  @include mat.theme((color: (primary: brand.$primary-palette, tertiary: brand.$tertiary-palette), typography: 'Plus Jakarta Sans', density: 0));
  @media (prefers-contrast: more) {
    @include brand.high-contrast-overrides(color-scheme);
  }
}
```

Alternative: `isScss=false` yields `theme.css` with every `--mat-sys-*` variable written out using `light-dark()`; edit values directly.

### Pinning exact brand hex

Generated palettes produce tonal values, so the seed hex may not be the final role color. To make the UI show the exact brand hex, override system tokens (documented API):

```scss
html {
  @include mat.theme-overrides((
    primary: light-dark(#7118D6, #BE86FF),
    on-primary: light-dark(#FFFFFF, #1E0F36),
    secondary: light-dark(#4A2393, #D5B8FA),
    on-surface: light-dark(#240D43, #F4E9FF),
    surface: light-dark(#FFFFFF, #1E0F36),
    background: light-dark(#FFFFFF, #1E0F36),
  ));
}
```

The docs show `theme-overrides` taking token names without the `--mat-sys-` prefix (`primary-container: #84ffff`), and `mat.theme(..., $overrides: (...))` as an equivalent. Passing `light-dark(...)` as a value is **[unverified]** (values are plain CSS values in the example; it should be emitted as-is). Related tokens (`primary-container`, `on-primary-container`, `outline`, `outline-variant`, `surface-container*`) are derived from the generated palette, so override those too if they clash with the brand. Light gray page background with white cards: set `background`/`surface-container-low` to a light gray in light mode and keep cards on `surface` (white).

## System variables (--mat-sys-*)

Color: primary, on-primary, primary-container, on-primary-container, primary-fixed (and variants), inverse-primary; secondary and tertiary families; error, on-error, error-container, on-error-container; surface, on-surface, on-surface-variant, surface-variant, surface-dim, surface-bright, surface-container (-lowest, -low, -high, -highest), surface-tint, inverse-surface, inverse-on-surface; background, on-background; outline, outline-variant; scrim, shadow.

Typography: for body, display, headline, label, title in large/medium/small: `--mat-sys-<role>-<size>` (font shorthand) plus `-font`, `-line-height`, `-size`, `-tracking`, `-weight`. Example `font: var(--mat-sys-body-large)`.

Shape: `--mat-sys-corner-{none,extra-small,small,medium,large,extra-large,full}` = 0, 4px, 8px, 12px, 16px, 28px, 9999px (plus -top/-start/-end variants). Card 16px = `corner-large`.

Elevation: `--mat-sys-level0..level5` shadows **[names from the elevation section; verify in the guide]**.

Source for the full list: https://material.angular.dev/guide/theming-your-components

## color-scheme and light-dark()

`mat.theme` writes color variables as `light-dark(lightValue, darkValue)`. `light-dark()` uses the computed `color-scheme`. Without a `color-scheme`, light colors always apply. Values: `light`, `dark`, `light dark` (follow OS). Older browsers without `light-dark()`: set `theme-type: light` or `dark` explicitly.

Selector strategy (documented): `html { color-scheme: light; }` and `body.dark-mode { color-scheme: dark; }`. See color-scheme-switching.md.

## Fonts

Self-host Plus Jakarta Sans and JetBrains Mono with `@font-face` (variable font files, `font-display: swap`, preload the main file). The docs show Google Fonts as one option only; self-hosting is a project decision. Pass the family name as `plain-family`/`brand-family`.

## Prebuilt themes

Eight prebuilt CSS themes exist (four M3: azure-blue, rose-red, cyan-orange, magenta-violet). Do not use them when `mat.theme` is used.
