import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { Appearance } from './appearance';

class FakeMediaQuery extends EventTarget {
  matches: boolean;

  constructor(matches: boolean) {
    super();
    this.matches = matches;
  }

  change(matches: boolean): void {
    this.matches = matches;
    this.dispatchEvent(Object.assign(new Event('change'), { matches }));
  }
}

describe('Appearance', () => {
  let query: FakeMediaQuery;

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.style.colorScheme = '';
    query = new FakeMediaQuery(false);
    vi.spyOn(document.defaultView as Window, 'matchMedia').mockReturnValue(
      query as unknown as MediaQueryList,
    );
  });

  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
    document.documentElement.style.colorScheme = '';
  });

  it('follows the system when nothing is stored', () => {
    const appearance = TestBed.inject(Appearance);

    expect(appearance.choice()).toBe('System');
    expect(appearance.effective()).toBe('light');
    expect(document.documentElement.style.colorScheme).toBe('light dark');
  });

  it.each([
    ['Dark', 'dark', 'dark'],
    ['Light', 'light', 'light'],
  ] as const)('restores a stored %s choice', (stored, scheme, colorScheme) => {
    localStorage.setItem('aspiready-appearance', stored);

    const appearance = TestBed.inject(Appearance);

    expect(appearance.choice()).toBe(stored);
    expect(appearance.effective()).toBe(scheme);
    expect(document.documentElement.style.colorScheme).toBe(colorScheme);
  });

  it('ignores a stored value it does not know', () => {
    localStorage.setItem('aspiready-appearance', 'Sepia');

    expect(TestBed.inject(Appearance).choice()).toBe('System');
  });

  it('applies and persists a choice', () => {
    const appearance = TestBed.inject(Appearance);

    appearance.select('Dark');

    expect(appearance.effective()).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
    expect(localStorage.getItem('aspiready-appearance')).toBe('Dark');

    appearance.select('System');

    expect(document.documentElement.style.colorScheme).toBe('light dark');
    expect(localStorage.getItem('aspiready-appearance')).toBe('System');
  });

  it('follows a change of the system while on System', () => {
    const appearance = TestBed.inject(Appearance);

    query.change(true);

    expect(appearance.effective()).toBe('dark');

    query.change(false);

    expect(appearance.effective()).toBe('light');
  });

  it('keeps an explicit choice when the system changes', () => {
    const appearance = TestBed.inject(Appearance);
    appearance.select('Light');

    query.change(true);

    expect(appearance.effective()).toBe('light');
  });

  it('stops listening when destroyed', () => {
    const appearance = TestBed.inject(Appearance);
    TestBed.resetTestingModule();

    query.change(true);

    expect(appearance.effective()).toBe('light');
  });
});
