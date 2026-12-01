# System / Light / Dark switching

Facts from the docs: `light-dark()` colors follow `color-scheme`; Material does not read `prefers-color-scheme` itself; `color-scheme: light dark` follows the OS; the strategy of defining `color-scheme` under a selector is documented. Tailwind documents a three-way toggle with `matchMedia` and `localStorage`, run early in `<head>`.

## CSS

```scss
html { color-scheme: light dark; @include mat.theme((...)); }   // System (default)
html[data-scheme='light'] { color-scheme: light; }
html[data-scheme='dark']  { color-scheme: dark; }
```
Tailwind: `@custom-variant dark (&:where([data-scheme=dark], [data-scheme=dark] *));`

With this, System mode has no attribute: Material follows the OS through `color-scheme: light dark`. Tailwind `dark:` would not apply in System mode with OS dark, because it keys off the attribute. Avoid the gap by resolving always: set `data-scheme` to the effective value in every mode (below), and keep `color-scheme: light dark` only as the no-JS fallback.

## Preference rules

- Values: `system` (default), `light`, `dark`.
- Persist only explicit `light` or `dark` in `localStorage` (key `theme`). `system` removes the key. Wrap storage access in try/catch.
- While `system`, listen to `matchMedia('(prefers-color-scheme: dark)')` change events and update the resolved scheme live.

## Early script (avoids flash), in index.html head

```html
<script>
  (function () {
    var m = window.matchMedia('(prefers-color-scheme: dark)');
    var saved = null;
    try { saved = localStorage.getItem('theme'); } catch (e) {}
    var dark = saved ? saved === 'dark' : m.matches;
    document.documentElement.dataset.scheme = dark ? 'dark' : 'light';
  })();
</script>
```
If a Content-Security-Policy forbids inline scripts, use a nonce or hash, or accept a brief flash.

## Angular service (signals)

```ts
export type ThemePreference = 'system' | 'light' | 'dark';
const KEY = 'theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly doc = inject(DOCUMENT);
  private readonly media = this.doc.defaultView!.matchMedia('(prefers-color-scheme: dark)');
  private readonly systemDark = signal(this.media.matches);
  readonly preference = signal<ThemePreference>(this.read());
  readonly resolved = computed<'light' | 'dark'>(() =>
    this.preference() === 'system' ? (this.systemDark() ? 'dark' : 'light') : (this.preference() as 'light' | 'dark'));

  constructor() {
    this.media.addEventListener('change', (e) => this.systemDark.set(e.matches));
    effect(() => { this.doc.documentElement.dataset['scheme'] = this.resolved(); });
  }

  set(pref: ThemePreference): void {
    this.preference.set(pref);
    try {
      pref === 'system' ? localStorage.removeItem(KEY) : localStorage.setItem(KEY, pref);
    } catch { /* storage unavailable */ }
  }

  private read(): ThemePreference {
    try { const v = localStorage.getItem(KEY); return v === 'light' || v === 'dark' ? v : 'system'; }
    catch { return 'system'; }
  }
}
```
UI: a `mat-button-toggle-group` or menu with three options (System, Light, Dark), each with a text label and `aria-label`. Components, standalone, `inject()` per Angular skill conventions of the project.

## Notes

- Set `<meta name="color-scheme" content="light dark">` so native controls and the canvas match before CSS loads **[standard HTML, not from the two doc sets]**.
- SSR: the attribute cannot be known server-side without a cookie; keep the early script.
