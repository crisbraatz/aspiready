# ICU expressions: plural, select, nested

Sources:
- https://angular.dev/guide/i18n/prepare
- https://angular.dev/guide/i18n/translation-files

Syntax:

```
{ component_property, plural, pluralization_categories }
{ component_property, select, selection_categories }
```

Categories for plural: `zero`, `one`, `two`, `few`, `many`, `other`, plus exact `=0`, `=1`. `other` is the fallback. The docs warn that the default `en-US` plural function never matches `few` (returns only `one` or `other`). Follow CLDR rules per locale.

## Plural (source, en)

```html
<span i18n="@@notes.updated"
  >Updated
  {minutes(), plural, =0 {just now} =1 {one minute ago} other {{{ minutes() }} minutes ago}}</span
>
```

(Docs example uses `minutes`; reading a signal as `minutes()` is the standard signal call syntax.)

## Plural translations

CLDR categories (verify with a translator; not in the fetched pages): en: one, other. es: one, many (for millions, CLDR 42+), other. pt-BR: one, many (millions), other; note pt-BR treats 0 and 1 as `one`. Prefer exact matches `=0` and `=1` for those cases.

```
en:    {n, plural, =0 {No items} =1 {1 item} other {{{ n }} items}}
pt-BR: {n, plural, =0 {Nenhum item} =1 {1 item} other {{{ n }} itens}}
es:    {n, plural, =0 {Ningún elemento} =1 {1 elemento} other {{{ n }} elementos}}
```

Translators may add or remove cases to fit the language. Keep `{{ n }}` interpolations.

## Select

```html
<span i18n="@@profile.role"
  >{role(), select, admin {Administrator} member {Member} other {Guest}}</span
>
```

```
pt-BR: {role, select, admin {Administrador} member {Membro} other {Convidado}}
es:    {role, select, admin {Administrador} member {Miembro} other {Invitado}}
```

Grammatical gender and agreement vary; use select for gender and keep full phrases in each case (docs advise HTML markup inside cases when needed).

## Nested

```html
<span i18n="@@notes.updatedBy"
  >Updated:
  {minutes(), plural,
    =0 {just now}
    =1 {one minute ago}
    other {{{ minutes() }} minutes ago by {gender(), select, male {male} female {female} other {other}}}
  }
</span>
```

## In XLIFF

- Plural: translate the cases; add or remove cases per CLDR.
- Select: Angular extracts two units: the sentence unit with a `<x id="ICU">` placeholder (keep it, removing it removes the expression) and a `VAR_SELECT` unit with the clauses.
- Nested: also two units.

## In TypeScript

The `$localize` docs fetched do not describe ICU in tagged templates (uncertain). Prefer expressing plurals in templates, or use separate `$localize` messages chosen by code (`count === 1 ? one : other`) only when the language rules are trivial; otherwise render via a template.

## Rules

- Always include `other`.
- Mark the containing element with `i18n` and a custom ID.
- Do not split a sentence around an ICU expression across elements.
