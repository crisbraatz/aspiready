# Tailwind CSS 4 with Angular Material

Sources: https://tailwindcss.com/docs/installation/framework-guides/angular, https://tailwindcss.com/docs/installation/using-postcss, https://tailwindcss.com/docs/theme, https://tailwindcss.com/docs/preflight, https://tailwindcss.com/docs/adding-custom-styles, https://tailwindcss.com/docs/dark-mode (paraphrased).

## Setup (Angular guide)

1. `npm install tailwindcss @tailwindcss/postcss postcss --force` (the guide includes `--force`; check whether peer deps still need it).
2. `.postcssrc.json` in the project root: `{ "plugins": { "@tailwindcss/postcss": {} } }`.
3. In `src/styles.css`: `@import "tailwindcss";`.
4. Use utility classes in templates.

The Material Sass theme stays in its own `.scss` entry listed in `angular.json` `styles` (order: Tailwind css first or second makes no difference for layered vs unlayered, see below).

## Layers and cascade

`@import "tailwindcss"` expands to three layered imports under `@layer theme, base, components, utilities;`: theme.css in `theme`, preflight.css in `base`, utilities.css in `utilities`.

Facts and consequences (the first part is the CSS cascade standard, applied here **[inference]**):
- Styles outside any layer beat styles inside layers, regardless of order. Angular component styles and Material's theme CSS are unlayered, so Preflight (base layer) cannot override them. Material is not broken by Preflight.
- The reverse is the trap: Tailwind utilities are layered, so they lose against Material's own unlayered rules. `class="rounded-xl"` on a Material component usually does nothing. Use `mat.<component>-overrides`.
- Your own global CSS that must be below utilities goes in `@layer base` or `@layer components`. Global CSS outside layers beats utilities; keep it minimal.
- Preflight effects worth knowing: zero margins/padding, `border: 0 solid` on all elements (so the `border` utility yields 1px solid currentColor, set the color with `border-outline-variant`), unstyled headings and lists, block-level media. Plain-HTML content inside your own components needs Tailwind classes or `@layer base` rules.
- If Preflight must go: write `@layer theme, base, components, utilities;` then import `tailwindcss/theme.css` with `layer(theme)` and `tailwindcss/utilities.css` with `layer(utilities)`, omitting preflight.css.
- Fallback if a conflict is observed: confirm in devtools which rule wins before changing anything. Do not add `important` to utilities globally (the `important` option exists on the utilities import) unless there is no alternative.

## One source of truth: map Tailwind tokens to Material

Use `@theme inline`, because the values reference other variables (documented reason: without `inline`, the variable reference can resolve at the wrong DOM level).

```css
@import "tailwindcss";

@theme inline {
  --color-primary: var(--mat-sys-primary);
  --color-on-primary: var(--mat-sys-on-primary);
  --color-secondary: var(--mat-sys-secondary);
  --color-surface: var(--mat-sys-surface);
  --color-surface-low: var(--mat-sys-surface-container-low);
  --color-on-surface: var(--mat-sys-on-surface);
  --color-muted: var(--mat-sys-on-surface-variant);
  --color-outline: var(--mat-sys-outline);
  --color-outline-variant: var(--mat-sys-outline-variant);
  --color-error: var(--mat-sys-error);
  --radius-card: var(--mat-sys-corner-large);
  --radius-control: var(--mat-sys-corner-small);
  --font-sans: 'Plus Jakarta Sans', system-ui, sans-serif;
  --font-mono: 'JetBrains Mono', ui-monospace, monospace;
}
```

Namespaces: `--color-*` makes color utilities, `--radius-*` makes `rounded-*`, `--font-*` makes `font-*`. To drop Tailwind's default palette so only brand colors exist, put `--color-*: initial;` in a `@theme` block (a reset of the namespace) before the aliases **[reset in combination with `inline` is documented separately; test the build]**. Referenced `--mat-sys-*` are defined at runtime by Material on `html`, so they are available everywhere.

Because tokens flip with `color-scheme`, `bg-surface` is already correct in dark mode; no `dark:` needed.

## Division of labor

- Tailwind: flex/grid, gap, padding, margin, width, responsive breakpoints (`md:`, `lg:`), container queries, typography utilities for your own text, page chrome (sidebar, header, card wrappers made of plain elements).
- Material: buttons, form fields, dialogs, menus, tables, chips, tabs, date pickers, snackbars. Style them via the theme and overrides only.
- Layout classes may go on Material hosts for placement (`class="w-full"`, `col-span-2`, `mt-4`), not for appearance (radius, color, border, font).
- Mono text (IDs, code): `font-mono`.

## Dark variant alignment

Tailwind's `dark` variant follows `prefers-color-scheme` by default; override it to the same switch Material uses. Documented patterns use a class or data attribute with `@custom-variant`:

```css
@custom-variant dark (&:where([data-scheme=dark], [data-scheme=dark] *));
```
The app sets `data-scheme="light|dark"` (the resolved scheme) and the matching `color-scheme` on `html` (see color-scheme-switching.md), so Material `light-dark()` and Tailwind `dark:` always agree.

## Scanning

Tailwind detects classes in source files automatically; if templates live outside the project root, add `@source` (a v4 directive, not covered on the pages read **[unverified]**).
