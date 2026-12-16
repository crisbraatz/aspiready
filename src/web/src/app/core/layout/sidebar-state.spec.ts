import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { SidebarState } from './sidebar-state';

describe('SidebarState', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('starts expanded when nothing is stored', () => {
    expect(TestBed.inject(SidebarState).collapsed()).toBe(false);
  });

  it('restores a stored collapsed choice', () => {
    localStorage.setItem('aspiready-sidebar', 'collapsed');

    expect(TestBed.inject(SidebarState).collapsed()).toBe(true);
  });

  it.each(['expanded', 'wide', ''])('ignores the stored value "%s"', (stored) => {
    localStorage.setItem('aspiready-sidebar', stored);

    expect(TestBed.inject(SidebarState).collapsed()).toBe(false);
  });

  it('stores each choice and survives a reload', () => {
    const state = TestBed.inject(SidebarState);

    state.toggle();

    expect(state.collapsed()).toBe(true);
    expect(localStorage.getItem('aspiready-sidebar')).toBe('collapsed');

    state.toggle();

    expect(state.collapsed()).toBe(false);
    expect(localStorage.getItem('aspiready-sidebar')).toBe('expanded');

    state.toggle();
    TestBed.resetTestingModule();

    expect(TestBed.inject(SidebarState).collapsed()).toBe(true);
  });

  it('keeps working when storage is blocked', () => {
    vi.spyOn(window, 'localStorage', 'get').mockImplementation(() => {
      throw new Error('blocked');
    });
    const state = TestBed.inject(SidebarState);

    expect(state.collapsed()).toBe(false);

    state.toggle();

    expect(state.collapsed()).toBe(true);
  });
});
