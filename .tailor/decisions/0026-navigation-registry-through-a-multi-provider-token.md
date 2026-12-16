# 26. Register shell navigation through a multi-provider token

Status: Accepted · 2026-12-15

## Context

The app shell and the admin shell need sidebar items that come from many features. Adopters add features and
must be able to add items without editing the shells. Visibility depends on the role in the current
organization and on the platform administrator flag. ADR 0016 puts layouts in `core/` and features in
`features/<area>/`, so `core` must not know which features exist.

## Decision

- Each area declares its `NavigationItem`s in `<area>.navigation.ts`: id, area (`app` or `admin`), translated
  label, icon, path relative to the area base, order and an optional visibility rule over `NavigationContext`
  (organization id and role, platform administrator flag), plus optional extra path prefixes (`matches`) that keep an item active under a different prefix than its own
  path (nested pages under the path are already active), and an optional `global` flag for items that link to
  the application root instead of an organization.
- The items are registered in `app.config.ts` with `provideNavigation(...)`, which adds them to the multi
  provider `NAVIGATION_ITEMS` token.
- The shells read the token through the root `Navigation` service, which filters by area and visibility,
  sorts by `order` and finds the active item from the URL. Shells recompute from signals, so visibility
  follows the current organization and account.
- Visibility is presentation only. The API authorizes every request.

## Alternatives

- One central navigation file: every feature edits a shared file, adopters get merge conflicts, and `core`
  would know the features.
- Items derived from route `data`: couples navigation to lazy route loading, items are unknown until the route
  configuration loads, and nested routes and ordering get awkward.

## Consequences

- Features own their items; adding one is one file plus one line in `app.config.ts`.
- Item modules load eagerly (small, no components).
- Duplicate ids fail at startup with a clear message.
- The README documents the contract for adopters.
