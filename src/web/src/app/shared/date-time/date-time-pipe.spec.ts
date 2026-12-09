import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { DateTimePipe } from './date-time-pipe';

describe('DateTimePipe', () => {
  function transform(locale: string, value = '2026-12-09T09:12:45Z'): string {
    TestBed.configureTestingModule({ providers: [{ provide: LOCALE_ID, useValue: locale }] });

    return TestBed.runInInjectionContext(() => new DateTimePipe().transform(value));
  }

  it('writes the date and the time without seconds', () => {
    const text = transform('en-US');

    expect(text).toContain('Dec 9, 2026');
    expect(text).not.toMatch(/:\d{2}:\d{2}/);
  });

  it('writes nothing for an empty value', () => {
    expect(transform('en-US', '')).toBe('');
  });

  it('follows the locale', () => {
    expect(transform('pt-BR')).toContain('dez.');
  });

  it('writes nothing for a value that is not a date', () => {
    expect(transform('en-US', 'not a date')).toBe('');
  });
});
