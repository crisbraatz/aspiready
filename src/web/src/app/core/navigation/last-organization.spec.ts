import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { LastOrganization } from './last-organization';

const key = 'aspiready-organization';
const id = '0193a1c2-7b4e-7d3a-9f10-2c4d5e6f7a8b';

describe('LastOrganization', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it('remembers and reads the organization id', () => {
    const service = TestBed.inject(LastOrganization);

    service.remember(id);

    expect(localStorage.getItem(key)).toBe(id);
    expect(service.read()).toBe(id);
  });

  it('reads nothing when nothing was stored', () => {
    expect(TestBed.inject(LastOrganization).read()).toBeNull();
  });

  it.each(['', 'not-a-uuid', '../organizations', '<script>', `${id}extra`, ` ${id}`])(
    'ignores the malformed stored value %j',
    (stored) => {
      localStorage.setItem(key, stored);

      expect(TestBed.inject(LastOrganization).read()).toBeNull();
    },
  );

  it('does not store a malformed id', () => {
    TestBed.inject(LastOrganization).remember('not-a-uuid');

    expect(localStorage.getItem(key)).toBeNull();
  });

  it('keeps working when storage is blocked', () => {
    vi.spyOn(window, 'localStorage', 'get').mockImplementation(() => {
      throw new Error('blocked');
    });
    const service = TestBed.inject(LastOrganization);

    expect(service.read()).toBeNull();
    expect(() => {
      service.remember(id);
    }).not.toThrow();
  });
});
