import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';

import { isSixDigitCode, normalizeSixDigitCode, totpCodeForm } from './totp-code';

describe('TOTP code', () => {
  it('removes spaces', () => {
    expect(normalizeSixDigitCode(' 123 456 ')).toBe('123456');
  });

  it.each(['123456', '123 456', '000000'])('accepts %j', (value) => {
    expect(isSixDigitCode(value)).toBe(true);
  });

  it.each(['', '12345', '1234567', 'abcdef', '12345a', '123-456'])('rejects %j', (value) => {
    expect(isSixDigitCode(value)).toBe(false);
  });
});

describe('totpCodeForm', () => {
  function create(): ReturnType<typeof totpCodeForm> {
    return TestBed.runInInjectionContext(() => totpCodeForm());
  }

  it('shows nothing before a submit was tried', () => {
    const code = create();
    code.model.set({ code: '12' });

    expect(code.errorMessage()).toBeNull();
  });

  it('reports the format problem after a submit and does not run the action', async () => {
    const code = create();
    const action = vi.fn<() => Promise<void>>();
    code.model.set({ code: '12' });

    code.submit(action);
    await Promise.resolve();

    expect(code.errorMessage()).toBe('Enter the 6‑digit code from your authenticator app.');
    expect(action).not.toHaveBeenCalled();
  });

  it('reports the format problem it was created with', async () => {
    const code = TestBed.runInInjectionContext(() => totpCodeForm('recovery.code.format'));
    code.model.set({ code: '12' });

    code.submit(vi.fn<() => Promise<void>>());
    await Promise.resolve();

    expect(code.errorMessage()).toBe('Enter the 6‑digit code from your e-mail.');
  });

  it('runs the action for a valid code', async () => {
    const code = create();
    const action = vi.fn<() => Promise<void>>().mockResolvedValue();
    code.model.set({ code: '123 456' });

    code.submit(action);
    await Promise.resolve();

    expect(action).toHaveBeenCalledOnce();
    expect(code.errorMessage()).toBeNull();
  });

  it('keeps a server rejection until the code changes', async () => {
    const code = create();
    code.model.set({ code: '123456' });
    code.submit(() => Promise.resolve());
    await Promise.resolve();

    code.rejectWith('totp.codeInvalid');

    expect(code.errorMessage()).toBe(
      "That code isn't valid. Check your authenticator app and try again.",
    );

    code.model.set({ code: '654321' });

    expect(code.errorMessage()).toBeNull();
  });

  it('marks the field as an error only after a submit attempt', async () => {
    const code = create();
    code.model.set({ code: '12' });

    expect(code.errorStateMatcher.isErrorState(null, null)).toBe(false);

    code.submit(() => Promise.resolve());
    await Promise.resolve();

    expect(code.errorStateMatcher.isErrorState(null, null)).toBe(true);
    expect(code.errorStateMatcher.isSignalErrorState?.(null)).toBe(true);

    code.model.set({ code: '123456' });

    expect(code.errorStateMatcher.isErrorState(null, null)).toBe(false);
  });

  it('forgets the code and the attempt on reset', async () => {
    const code = create();
    code.model.set({ code: '12' });
    code.submit(() => Promise.resolve());
    await Promise.resolve();

    code.reset();

    expect(code.model().code).toBe('');
    expect(code.errorMessage()).toBeNull();
  });
});
