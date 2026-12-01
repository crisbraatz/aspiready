# Accessibility with Material tokens

Sources: https://material.angular.dev/guide/theming (strong focus indicators, density), palette schematic README (contrast, high contrast), https://tailwindcss.com/docs/preflight (list semantics note).

## Contrast

- Pair roles that Material designs as pairs: `primary` with `on-primary`, `surface` with `on-surface`, `*-container` with `on-*-container`. Do not put arbitrary text colors on them.
- Generated palettes are optimized for contrast. Once you pin exact brand hex with `theme-overrides`, you own the contrast: required ratios are WCAG 4.5:1 for normal text and 3:1 for large text and UI boundaries. Brand pairs to verify with a checker: #240D43 on #FFFFFF, white on #7118D6, #F4E9FF on #1E0F36, #1E0F36 on #BE86FF, secondary colors when used as text, thin borders on the light gray background (3:1 for essential UI boundaries). Results were not computed here.
- Muted text: use `on-surface-variant`, not opacity tricks. Do not convey state by color alone.
- Optional: generate with `includeHighContrast` and apply `high-contrast-overrides(color-scheme)` inside `@media (prefers-contrast: more)`.

## Focus

`mat.strong-focus-indicators()` renders visible outlines on focused Material elements (default color: the theme's secondary; adjust with `strong-focus-indicators-theme($color)`; config map keys `border-color`, `border-style`, `border-width`, `border-radius`). Ensure the secondary color contrasts with both backgrounds; in dark mode #D5B8FA on #1E0F36 is the intended pair (verify). For your own elements use `focus-visible:outline-2 focus-visible:outline-primary` with Tailwind. Never remove outlines without a replacement.

## Density

Density 0 default. Negative density can hurt users of assistive technology and touch users (docs). Use -1 or lower only in dense data tables, keep touch targets large on mobile, and never apply it to pop-up contexts (it does not affect them anyway).

## Other

- Preflight removes list markers: add `role="list"` to unstyled lists you still want announced by VoiceOver (Tailwind note).
- Respect `prefers-reduced-motion` with Tailwind `motion-reduce:` variants for your own animations.
- Scheme switcher: keyboard operable, labelled options, state exposed (`aria-pressed` or selected state).
