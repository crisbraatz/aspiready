import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';

import {
  isRecoveryKey,
  normalizeRecoveryKey,
  recoveryProofForm,
  RecoveryProofForm,
} from './recovery-proof-form';

const validKey = ['ABCD', 'EFGH', 'JKMN', 'PQRS', 'TVWX', 'YZ01', '2345', '6789'].join('-');

describe('recovery key', () => {
  it('removes hyphens and spaces and upper-cases', () => {
    expect(normalizeRecoveryKey(' abcd-efgh jkmn ')).toBe('ABCDEFGHJKMN');
  });

  it.each([
    validKey,
    validKey.toLowerCase(),
    validKey.replaceAll('-', ' '),
    validKey.replaceAll('-', ''),
  ])('accepts %j', (value) => {
    expect(isRecoveryKey(value)).toBe(true);
  });

  it.each([
    '',
    'ABCD-EFGH',
    `${validKey}A`,
    validKey.replace('A', 'I'),
    validKey.replace('A', 'U'),
  ])('rejects %j', (value) => {
    expect(isRecoveryKey(value)).toBe(false);
  });
});

describe('recoveryProofForm', () => {
  function create(): RecoveryProofForm {
    return TestBed.runInInjectionContext(() => recoveryProofForm());
  }

  it('shows nothing before a submit was tried', () => {
    const proof = create();
    proof.model.set({ code: '12', recoveryKey: 'AB' });

    expect(proof.codeError()).toBeNull();
    expect(proof.keyError()).toBeNull();
  });

  it('reports both format problems after a submit and does not run the action', async () => {
    const proof = create();
    const action = vi.fn<() => Promise<void>>();
    proof.model.set({ code: '12', recoveryKey: 'AB' });

    proof.submit(action);
    await Promise.resolve();

    expect(proof.codeError()).toBe('Enter the 6‑digit code from your e-mail.');
    expect(proof.keyError()).toBe('Enter all 32 characters of your recovery key.');
    expect(proof.codeErrorStateMatcher.isErrorState(null, null)).toBe(true);
    expect(proof.keyErrorStateMatcher.isErrorState(null, null)).toBe(true);
    expect(action).not.toHaveBeenCalled();
  });

  it('runs the action when both fields are valid', async () => {
    const proof = create();
    const action = vi.fn<() => Promise<void>>().mockResolvedValue();
    proof.model.set({ code: '123 456', recoveryKey: validKey });

    proof.submit(action);
    await vi.waitFor(() => {
      expect(action).toHaveBeenCalledOnce();
    });

    expect(proof.codeError()).toBeNull();
    expect(proof.keyError()).toBeNull();
  });

  it('shows a server rejection on its field until that field changes', async () => {
    const proof = create();
    proof.model.set({ code: '123456', recoveryKey: validKey });
    proof.submit(() => Promise.resolve());
    await Promise.resolve();

    proof.rejectWith('code', 'recovery.code.format');

    expect(proof.codeError()).toBe('Enter the 6‑digit code from your e-mail.');
    expect(proof.keyError()).toBeNull();
    proof.model.update((model) => ({ ...model, code: '654321' }));
    expect(proof.codeError()).toBeNull();
  });

  it('shows a server rejection of the key on the key field', async () => {
    const proof = create();
    proof.model.set({ code: '123456', recoveryKey: validKey });
    proof.submit(() => Promise.resolve());
    await Promise.resolve();

    proof.rejectWith('recoveryKey', 'recovery.key.format');

    expect(proof.keyError()).toBe('Enter all 32 characters of your recovery key.');
    expect(proof.codeError()).toBeNull();
  });
});
