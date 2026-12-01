# Marking text for translation

Sources:
- https://angular.dev/guide/i18n/prepare
- https://angular.dev/guide/i18n/manage-marked-text
- https://angular.dev/guide/i18n/add-package

## Templates: i18n attribute

Put `i18n` on each element holding fixed text.

```html
<h1 i18n>Hello i18n!</h1>
```

Without a wrapper element, use `<ng-container>` (rendered as a comment, no DOM element):

```html
<ng-container i18n>I don't output any element</ng-container>
```

## Metadata syntax

`i18n="{meaning}|{description}@@{custom_id}"`, all parts optional.

- meaning: intent of the text; affects the generated ID (same text, different meaning = separate translations, e.g. "right" correct vs. direction).
- description: extra context for translators; does not affect the ID. Text with the same meaning and different descriptions is extracted once.
- custom ID: `@@id` (see below).

```html
<h1 i18n="site header|An introduction header for this sample">Hello i18n!</h1>
<h1 i18n="@@introductionHeader">Hello i18n!</h1>
<h1 i18n="An introduction header for this sample@@introductionHeader">Hello i18n!</h1>
<h1 i18n="site header|An introduction header for this sample@@introductionHeader">Hello i18n!</h1>
```

## Attributes: i18n-<attr>

```html
<img [src]="logo" i18n-title title="Angular logo" alt="Angular logo" />
<img i18n-alt="meaning|description@@brand.logo.alt" alt="Logo" />
```

Only static attribute values are translated; bound attributes (`[title]="x"`) are not (use `$localize` in TS and bind the result). This restriction is standard Angular behavior; the fetched page does not state it explicitly (uncertain wording).

## Interpolation placeholder names

```html
<p i18n>Hello, {{ username //i18n(ph="name") }}!</p>
```

Names placeholders so translators see `name` instead of `INTERPOLATION`.

## $localize in TypeScript

```ts
import {$localize} from '@angular/localize/init';   // documented import

$localize`string_to_translate`;
$localize`:{i18n_metadata}:string_to_translate`;
$localize`string_to_translate ${variable_name}:placeholder_name:`;
$localize`Hello, ${username}:name:!`;
$localize`:site header|An introduction header for this sample:Hello i18n!`;
```

`ng add @angular/localize` adds `types: ["@angular/localize"]` to tsconfig and `/// <reference types="@angular/localize" />` to `main.ts`. Package goes to `devDependencies` unless `--use-at-runtime`.

## Custom IDs

- Template: `<h1 i18n="@@introductionHeader">`; with description `i18n="Description@@id"`; with meaning `i18n="meaning|Description@@id"`.
- TypeScript: `` $localize`:@@introductionHeader:Hello i18n!` ``.
- Extractor creates the unit with that ID; changing the text does not change the ID (translation may drift from the new source; review on change).
- Must be unique. Two elements with the same ID and different text: only the first is extracted and its translation is applied to both (docs example: `Hello` / `Good bye` with ID `myId` both render `Bonjour`).

Project convention (not from the docs): `area.screen.element`, lower camel segments, e.g. `auth.signIn.title`, `errors.orders.notFound`.

## What not to mark

The docs give no explicit exclusion list. Project guidance: do not mark identifiers, route paths, URLs, CSS classes, test ids, log and console messages, enum values exchanged with the API, and constant brand names. Mark everything a user reads, including `aria-label`, `placeholder`, `title`, `alt`, snackbar and dialog texts.

## Do not

- Concatenate fragments (`'Hello ' + name`); grammar differs per language.
- Put HTML tags inside TS `$localize` strings and expect rendering; use templates for markup.
- Reuse one ID for different texts.
