# Extraction and translation catalogs

Sources:
- https://angular.dev/guide/i18n/translation-files
- https://angular.dev/guide/i18n/merge
- https://angular.dev/guide/i18n/locale-id
- https://angular.dev/guide/i18n/manage-marked-text

## Extract

```bash
ng extract-i18n --format xlf2 --output-path src/locale --out-file messages.xlf
```

Options: `--format`, `--out-file`, `--output-path`. Formats: ARB, JSON, XLIFF 1.2 (`xlf`), XLIFF 2 (`xlf2`), XMB/XTB. Default without options: `messages.xlf` in the project root (the docs' examples use XLIFF 1.2; this project uses `xlf2`). `ng extract-i18n` can also be set in angular.json (`extract-i18n` target options such as `format`, `outputPath`; not shown in fetched pages, verify in the CLI schema).

## Per-locale files

1. Extract the source catalog.
2. Copy to `src/locale/messages.pt-BR.xlf` and `messages.es.xlf`.
3. Translate.

The docs describe translating by duplicating `<source>` as `<target>`. Do not change `id` values. XLIFF 2.0 structure (units with `<segment><source/><target/></segment>`) is not shown in the fetched pages; the following is the standard XLIFF 2.0 shape (verify against the file the CLI generates):

```xml
<unit id="auth.signIn.title">
  <notes><note category="description">Heading of the sign-in page</note></notes>
  <segment>
    <source>Sign in</source>
    <target>Entrar</target>
  </segment>
</unit>
```

## Updating after source changes

The docs do not document an automatic merge command (uncertain; no `ng extract-i18n --merge` is documented in fetched pages). Process:

1. Re-run `ng extract-i18n`; diff the new source catalog against the previous one.
2. For each new or changed `id`, add or update the unit in `messages.pt-BR.xlf` and `messages.es.xlf` with a `<target>`.
3. Remove units whose IDs no longer exist.
4. Build; `i18nMissingTranslation: "error"` lists anything missing.

With custom IDs, text edits keep the ID, so a changed source message keeps its old translation silently: review changed source text and update the targets in the same change. Without custom IDs, changed text or meaning produces a new ID.

## angular.json

```json
"i18n": {
  "sourceLocale": "en",
  "locales": {
    "pt-BR": { "translation": "src/locale/messages.pt-BR.xlf" },
    "es": { "translation": "src/locale/messages.es.xlf" }
  }
}
```

- `sourceLocale`: string (default `en-US`) or object `{ "code", "baseHref", "subPath" }`.
- `locales`: id to translation file (string, array of files, or object with `translation`, `baseHref`, `subPath`).
- Locale IDs follow Unicode/CLDR (BCP 47 based): `pt-BR`, `es`, `en`. Source locale `en` here; the docs' default is `en-US`, so declare `en` explicitly. Confirm Angular has locale data for `en` (it does for `en`; `en-US` is built in).

## Build options

```json
"build": {
  "options": {
    "localize": true,
    "i18nMissingTranslation": "error"
  },
  "configurations": {
    "en":    { "localize": ["en"] },
    "pt-BR": { "localize": ["pt-BR"] },
    "es":    { "localize": ["es"] }
  }
}
```

- `localize`: `true` (all), array (some), `false` (off).
- `i18nMissingTranslation`: `error` (fails), `warning` (default), `ignore`.
- `i18nDuplicateTranslation`: not covered by the fetched docs (uncertain).
- Compose: `ng build --configuration=production,pt-BR`.
- Requires AOT.

A configuration named like a locale and a `localize: [..]` entry pair well with `ng serve --configuration=pt-BR`. Check that the `serve` target defines matching `buildTarget` configurations (`"pt-BR": { "buildTarget": "app:build:development,pt-BR" }`); this wiring is standard CLI but not in the fetched pages.

## Output layout

Each locale lands in its own directory under `outputPath` (e.g. `dist/app/browser/en`, `/pt-BR`, `/es`), with `lang` on `<html>` and `<base href>` = configured `baseHref` + locale `subPath` (default subPath = locale id). `sourceLocale` object with `"subPath": ""` serves the source locale from `/`.

To keep `/en/`, `/pt-BR/`, `/es/` all prefixed, leave `subPath` defaults and do not set an empty subPath.
