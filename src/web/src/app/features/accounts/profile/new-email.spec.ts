import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';

import { maximumEmailLength, newEmailForm } from './new-email';

describe('newEmailForm', () => {
  function create(): ReturnType<typeof newEmailForm> {
    return TestBed.runInInjectionContext(() => newEmailForm());
  }

  it('shows no error before the first attempt', () => {
    const form = create();

    expect(form.errorMessage()).toBeNull();
  });

  it.each(['', '   ', 'no-at-sign', 'two@@example.test', 'with space@example.test'])(
    'rejects %j after an attempt without running the action',
    (value) => {
      const form = create();
      const action = vi.fn(() => Promise.resolve());
      form.model.set({ email: value });

      form.submit(action);

      expect(form.errorMessage()).toBe('Enter a valid e-mail address.');
      expect(action).not.toHaveBeenCalled();
    },
  );

  it('rejects an address longer than the maximum', () => {
    const form = create();
    form.model.set({ email: `${'a'.repeat(maximumEmailLength)}@example.test` });

    form.submit(() => Promise.resolve());

    expect(form.errorMessage()).toBe('Enter a valid e-mail address.');
  });

  it('runs the action for a valid address and trims it', async () => {
    const form = create();
    const action = vi.fn(() => Promise.resolve());
    form.model.set({ email: '  new@example.test ' });

    form.submit(action);

    await vi.waitFor(() => {
      expect(action).toHaveBeenCalledOnce();
    });
    expect(form.cleanEmail()).toBe('new@example.test');
  });

  it('shows a server rejection until the address changes', () => {
    const form = create();
    form.model.set({ email: 'ana@example.test' });
    form.submit(() => Promise.resolve());

    form.rejectWith('emailChange.sameAddress');

    expect(form.errorMessage()).toBe("That's already your e-mail address. Enter a different one.");

    form.model.set({ email: 'other@example.test' });

    expect(form.errorMessage()).toBeNull();
  });
});
