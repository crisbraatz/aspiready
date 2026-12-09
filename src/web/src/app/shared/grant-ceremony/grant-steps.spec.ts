import { ElementRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatInput } from '@angular/material/input';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { totpCodeForm } from '../totp-code/totp-code';
import { CodeStepOutcome, GrantCeremony, PasskeyStepOutcome } from './grant-ceremony';
import { GrantedOutcome, GrantSteps } from './grant-steps';

describe('GrantSteps', () => {
  const start = vi.fn<(action: string, resourceId?: string) => Promise<PasskeyStepOutcome>>();
  const submitCode = vi.fn<(code: string) => Promise<CodeStepOutcome>>();
  const prepare = vi.fn<(action: string, resourceId?: string) => void>();
  const reset = vi.fn<() => void>();
  const onGranted = vi.fn<(grantId: string) => Promise<GrantedOutcome>>();
  const grantId = signal<string | null>('grant-1');

  beforeEach(() => {
    start.mockReset();
    submitCode.mockReset();
    prepare.mockReset();
    reset.mockReset();
    onGranted.mockReset();
    grantId.set('grant-1');
    TestBed.configureTestingModule({
      providers: [
        {
          provide: GrantCeremony,
          useValue: {
            start,
            submitCode,
            prepare,
            reset,
            grantId,
            attemptsRemaining: signal(null),
            problemCode: signal('problem.generic'),
          },
        },
      ],
    });
  });

  function createFor(resourceId: string): GrantSteps<'key'> {
    return TestBed.runInInjectionContext(
      () =>
        new GrantSteps<'key'>({
          action: 'platformAdministrator.grant',
          resourceId,
          code: totpCodeForm(),
          heading: signal(new ElementRef(document.createElement('h2'))),
          codeInput: signal<MatInput | undefined>(undefined),
          onGranted,
        }),
    );
  }

  function create(): { steps: GrantSteps<'key'>; code: ReturnType<typeof totpCodeForm> } {
    return TestBed.runInInjectionContext(() => {
      const code = totpCodeForm();
      const steps = new GrantSteps<'key'>({
        action: 'regenerate-recovery-key',
        code,
        heading: signal(new ElementRef(document.createElement('h2'))),
        codeInput: signal<MatInput | undefined>(undefined),
        onGranted,
      });

      return { steps, code };
    });
  }

  it('prepares the grant for the action and starts on the passkey step', () => {
    const { steps } = create();

    expect(prepare).toHaveBeenCalledWith('regenerate-recovery-key', undefined);
    expect(steps.step()).toBe('passkey');
    expect(steps.busy()).toBe(false);
  });

  it('binds the ceremony to the target resource', async () => {
    start.mockResolvedValue('codeRequired');
    const steps = createFor('account-2');

    await steps.usePasskey();

    expect(prepare).toHaveBeenCalledWith('platformAdministrator.grant', 'account-2');
    expect(start).toHaveBeenCalledWith('platformAdministrator.grant', 'account-2');
  });

  it('moves to the code step when the account also needs a code', async () => {
    start.mockResolvedValue('codeRequired');
    const { steps } = create();

    await steps.usePasskey();

    expect(steps.step()).toBe('code');
    expect(onGranted).not.toHaveBeenCalled();
  });

  it('hands the grant over once the passkey alone is enough', async () => {
    start.mockResolvedValue('granted');
    onGranted.mockResolvedValue('done');
    const { steps } = create();

    await steps.usePasskey();

    expect(onGranted).toHaveBeenCalledWith('grant-1');
    expect(steps.notice()).toBeNull();
  });

  it('shows a notice when the passkey step does not complete', async () => {
    start.mockResolvedValue('cancelled');
    const { steps } = create();

    await steps.usePasskey();

    expect(steps.step()).toBe('passkey');
    expect(steps.noticeMessage()).not.toBeNull();
  });

  it('starts over with an expired notice when the grant has expired', async () => {
    start.mockResolvedValue('granted');
    onGranted.mockResolvedValue('expired');
    const { steps } = create();

    await steps.usePasskey();

    expect(reset).toHaveBeenCalledOnce();
    expect(steps.notice()).toBe('expired');
    expect(steps.step()).toBe('passkey');
  });

  it('keeps the step and shows the problem when the granted action fails', async () => {
    start.mockResolvedValue('granted');
    onGranted.mockResolvedValue({ problem: 'problem.generic' });
    const { steps } = create();

    await steps.usePasskey();

    expect(steps.notice()).toEqual({ problem: 'problem.generic' });
  });

  it('rejects a wrong code on the code field and stays on the code step', async () => {
    start.mockResolvedValue('codeRequired');
    submitCode.mockResolvedValue('wrong');
    const { steps, code } = create();
    await steps.usePasskey();
    code.model.set({ code: '123456' });

    steps.submitCode();
    await vi.waitFor(() => {
      expect(submitCode).toHaveBeenCalledWith('123456');
    });
    await vi.waitFor(() => {
      expect(steps.busy()).toBe(false);
    });

    expect(steps.step()).toBe('code');
    expect(code.errorMessage()).not.toBeNull();
  });

  it('accepts a right code and hands the grant over', async () => {
    start.mockResolvedValue('codeRequired');
    submitCode.mockResolvedValue('granted');
    onGranted.mockResolvedValue('done');
    const { steps, code } = create();
    await steps.usePasskey();
    code.model.set({ code: '123456' });

    steps.submitCode();
    await vi.waitFor(() => {
      expect(onGranted).toHaveBeenCalledWith('grant-1');
    });
  });

  it('can move to a step the caller owns', () => {
    const { steps } = create();

    steps.moveTo('key');

    expect(steps.step()).toBe('key');
  });
});
