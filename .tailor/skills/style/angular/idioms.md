# Angular idioms: avoid / prefer

Complements the official `angular-developer` skill (`../../tech/angular/angular-developer`); it does not repeat
its API guidance. When a file already follows another consistent style, keep the file consistent
(https://angular.dev/style-guide#introduction). Every pair cites its source.

## Naming and files

### File names without role suffix, one concept per file
Avoid
```
user-profile.component.ts   export class UserProfileComponent {}
```
Prefer
```
user-profile.ts   user-profile.html   user-profile.css   user-profile.spec.ts
export class UserProfile {}
```
Why: files are named after the main identifier, hyphenated, sharing one base name; avoid `utils.ts`, `helpers.ts`, `common.ts`; organize by feature, not by `components/` or `services/` folders. If the project already uses suffixes, follow `naming-conventions.md` of the tech skill.
Source: https://angular.dev/style-guide#naming , https://angular.dev/style-guide#project-structure

### Handler named for the action
Avoid
```html
<button (click)="handleClick()">Save</button>
```
Prefer
```html
<button type="button" (click)="saveUserData()">Save</button>
```
Why: names describe what happens, not the trigger; use key modifiers like `(keydown.control.enter)`.
Source: https://angular.dev/style-guide#event-handlers

### Full names
Avoid `const usr = ...; const idx = ...;` Prefer `const user = ...; const index = ...;`
Why: readability universal rule. Source: https://angular.dev/style-guide#naming

## Dependency injection and members

### inject() over constructor injection
Avoid
```ts
constructor(private readonly http: HttpClient) {}
```
Prefer
```ts
private readonly http = inject(HttpClient);
```
Why: better inference, no field/constructor split. Source: https://angular.dev/style-guide#dependency-injection

### Member order
Avoid methods first, injected fields below.
Prefer injected dependencies, inputs, outputs, queries at the top, then state, then methods.
Source: https://angular.dev/style-guide#components-and-directives

### protected for template-only, readonly for Angular-initialized members
Avoid
```ts
fullName = computed(() => `${this.firstName()} ${this.lastName()}`);
name = input.required<string>();
```
Prefer
```ts
protected readonly fullName = computed(() => `${this.firstName()} ${this.lastName()}`);
readonly name = input.required<string>();
```
Why: narrows the public API; `readonly` on `input`, `model`, `output` and queries.
Source: https://angular.dev/style-guide#components-and-directives

### Short lifecycle hooks
Avoid logic inline in `ngOnInit`. Prefer `ngOnInit(): void { this.startLogging(); }` with `implements OnInit`.
Source: https://angular.dev/style-guide#lifecycle-hooks

## Components

### Signal inputs, outputs and model
Avoid
```ts
@Input() name = '';
@Output() saved = new EventEmitter<void>();
```
Prefer
```ts
readonly name = input('');
readonly saved = output<void>();
readonly value = model('');
```
Why: signal APIs are the current API; lint rule `@angular-eslint/prefer-signals`.
Source: https://angular.dev/guide/components/inputs , https://angular.dev/guide/components/outputs

### OnPush
Avoid `@Component({ selector: 'app-card', template: '...' })` with default change detection.
Prefer `@Component({ selector: 'app-card', changeDetection: ChangeDetectionStrategy.OnPush, ... })`.
Why: signals plus OnPush (or zoneless) cut checks. Source: https://angular.dev/best-practices/runtime-performance

### Host metadata
Avoid
```ts
@HostBinding('class.active') isActive = true;
@HostListener('click') onClick() {}
```
Prefer
```ts
host: { '[class.active]': 'isActive()', '(click)': 'toggle()' }
```
Why: decorators are legacy; rule `@angular-eslint/prefer-host-metadata-property`.
Source: https://angular.dev/guide/components/host-elements

### No ::ng-deep
Avoid `:host ::ng-deep .mat-mdc-button { ... }`
Prefer component styles, CSS custom properties or the library's theming API.
Why: deprecated, breaks encapsulation. Source: https://angular.dev/guide/components/styling

### Logic outside the template
Avoid `{{ items.filter(i => i.active).length }}` in the template.
Prefer `protected readonly activeCount = computed(() => this.items().filter((i) => i.active).length);`
Source: https://angular.dev/style-guide#components-and-directives

## Templates

### Control flow with track
Avoid
```html
<li *ngFor="let item of items">{{ item.name }}</li>
<div *ngIf="loaded; else loading">...</div>
```
Prefer
```html
@for (item of items(); track item.id) {
  <li>{{ item.name }}</li>
} @empty {
  <li>No items</li>
}
@if (loaded()) { ... } @else { ... }
```
Why: built-in control flow is the current syntax; track by a stable id.
Source: https://angular.dev/guide/templates/control-flow

### Class and style bindings
Avoid `<div [ngClass]="{ admin: isAdmin }" [ngStyle]="{ color: textColor }">`
Prefer `<div [class.admin]="isAdmin()" [style.color]="textColor()">`
Why: simpler and faster. Source: https://angular.dev/style-guide#components-and-directives

### Self-closing tags
Avoid `<app-user-card [user]="user()"></app-user-card>` Prefer `<app-user-card [user]="user()" />`
Source: https://angular.dev/guide/components (self-closing tags)

## State and data

### Derived state
Avoid a mutable field updated in an `effect`.
Prefer `computed()` for derived values, `linkedSignal()` for writable derived state, `resource()` / `httpResource()` for async data.
Source: https://angular.dev/guide/signals , https://angular.dev/guide/signals/linked-signal , https://angular.dev/guide/signals/resource

### Signal Forms
Avoid `new FormGroup({ name: new FormControl('') })` or `FormBuilder`.
Prefer a `signal` model bound with the Signal Forms API (see the tech skill `signal-forms.md`).
Source: https://angular.dev/guide/forms/signals/overview

## Code shape

### Early returns and blank lines between blocks
Avoid
```ts
save(): void {
  if (this.form.valid) {
    this.api.save(this.value());
    this.saved.emit();
  }
}
```
Prefer
```ts
save(): void {
  if (!this.form.valid) {
    return;
  }

  this.api.save(this.value());
  this.saved.emit();
}
```
Why: universal readability rules (`~/.tailor/app/core/readability.md`); the style guide says to keep hooks and logic short.
Source: https://angular.dev/style-guide#lifecycle-hooks

### No comments
Avoid any comment: `// increment counter`, workaround notes, TODOs, JSDoc on components, services or functions, commented-out code, `<!-- -->` in templates, `/* */` in styles.
Prefer clear names, small functions and tests that describe behavior.
Why: project rule. Comments exist only as API documentation shown in Scalar (backend); the frontend has none.
Source: project decision (2026-12-01)

## Tests

### Accessible queries and harnesses
Avoid `fixture.nativeElement.querySelector('.save-btn')`
Prefer Testing Library style `getByRole('button', { name: 'Save' })` (Playwright `page.getByRole`) or Angular CDK component harnesses (`loader.getHarness(MatButtonHarness)`).
Why: tests mirror what users and assistive technology perceive.
Source: https://angular.dev/guide/testing/component-harnesses-overview , https://playwright.dev/docs/locators#locate-by-role
