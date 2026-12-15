import { afterEach } from 'vitest';

function createMediaQueryList(query: string): MediaQueryList {
  const target = new EventTarget();

  return Object.assign(target, {
    matches: false,
    media: query,
    onchange: null,
    addListener: () => undefined,
    removeListener: () => undefined,
  });
}

Object.defineProperty(document.defaultView, 'matchMedia', {
  configurable: true,
  writable: true,
  value: createMediaQueryList,
});

afterEach(() => {
  localStorage.clear();
  document.documentElement.style.colorScheme = '';
});
