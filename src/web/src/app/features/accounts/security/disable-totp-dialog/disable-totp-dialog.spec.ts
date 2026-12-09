import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { describe, expect, it, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import {
  CodeStepOutcome,
  GrantCeremony,
  PasskeyStepOutcome,
} from '../../../../shared/grant-ceremony/grant-ceremony';
import { DisableResult, TotpManagement } from '../totp-management';
import { DisableTotpDialog } from './disable-totp-dialog';

describe('DisableTotpDialog', () => {
  const close = vi.fn<(result: boolean) => void>();
  const prepare = vi.fn<(action: string) => void>();
  const reset = vi.fn<() => void>();
  const start = vi.fn<(action: string) => Promise<PasskeyStepOutcome>>();
  const submitCode = vi.fn<(code: string) => Promise<CodeStepOutcome>>();
  const disable = vi.fn<(grantId: string) => Promise<DisableResult>>();

  async function render(
    options: { problemCode?: ProblemCode; attempts?: number | null } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    attempts: WritableSignal<number | null>;
  }> {
    const attempts = signal(options.attempts ?? null);
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: TotpManagement, useValue: { disable } },
      ],
    });
    TestBed.overrideComponent(DisableTotpDialog, {
      set: {
        providers: [
          {
            provide: GrantCeremony,
            useValue: {
              prepare,
              reset,
              start,
              submitCode,
              grantId: signal('grant-1'),
              problemCode: signal(options.problemCode ?? 'problem.generic'),
              attemptsRemaining: attempts,
            },
          },
        ],
      },
    });
    const fixture = TestBed.createComponent(DisableTotpDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      attempts,
    };
  }

  async function press(loader: HarnessLoader, text: string): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text }))).click();
  }

  async function reachCode(
    options: { attempts?: number | null } = {},
  ): Promise<Awaited<ReturnType<typeof render>>> {
    start.mockResolvedValue('codeRequired');
    const rendered = await render(options);
    await press(rendered.loader, 'Use passkey');

    return rendered;
  }

  async function turnOff(loader: HarnessLoader, code: string): Promise<void> {
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue(code);
    await press(loader, 'Turn off');
  }

  async function errorsOf(loader: HarnessLoader): Promise<string[]> {
    return (await loader.getHarness(MatFormFieldHarness)).getTextErrors();
  }

  it('starts with the passkey step of two and prepares the grant', async () => {
    const { element } = await render();

    expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 2');
    expect(element.textContent).toContain('Use your passkey to turn off two-step verification.');
    expect(prepare).toHaveBeenCalledWith('totp.disable', undefined);
    expect(element.querySelector('input')).toBeNull();
  });

  describe('passkey step', () => {
    it.each([
      [
        'cancelled',
        'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.',
      ],
      ['unsupported', "This browser can't use passkeys. Use a current browser or device."],
      ['failed', "We couldn't confirm it's you. Start again."],
    ] as const)('shows the %s outcome and stays on the step', async (outcome, message) => {
      start.mockResolvedValue(outcome);
      const { loader, element } = await render();

      await press(loader, 'Use passkey');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(message);
      expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
    });

    it('shows the problem of a ceremony that could not start', async () => {
      start.mockResolvedValue('error');
      const { loader, element } = await render({ problemCode: 'totp.notEnabled' });

      await press(loader, 'Use passkey');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Two-step verification is already off.',
      );
    });

    it('turns off at once when the grant needs no code', async () => {
      start.mockResolvedValue('granted');
      disable.mockResolvedValue({ kind: 'disabled' });
      close.mockClear();
      const { loader } = await render();

      await press(loader, 'Use passkey');

      expect(disable).toHaveBeenCalledWith('grant-1');
      expect(close).toHaveBeenCalledExactlyOnceWith(true);
    });

    it('closes without a change on Cancel', async () => {
      close.mockClear();
      const { loader } = await render();

      await press(loader, 'Cancel');

      expect(close).toHaveBeenCalledExactlyOnceWith(false);
    });
  });

  describe('code step', () => {
    it('asks for the code with the attempts left', async () => {
      const { element } = await reachCode({ attempts: 3 });

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Enter your code');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 2');
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('3 attempts left');
      expect(element.querySelector('input')?.getAttribute('autocomplete')).toBe('one-time-code');
      expect(element.querySelector('input')?.getAttribute('inputmode')).toBe('numeric');
    });

    it('turns off with a correct code and closes with a change', async () => {
      submitCode.mockResolvedValue('granted');
      disable.mockResolvedValue({ kind: 'disabled' });
      close.mockClear();
      const { loader } = await reachCode();

      await turnOff(loader, '123 456');

      expect(submitCode).toHaveBeenCalledWith('123 456');
      expect(disable).toHaveBeenCalledWith('grant-1');
      expect(close).toHaveBeenCalledExactlyOnceWith(true);
    });

    it('keeps the step after a wrong code and focuses the field', async () => {
      submitCode.mockResolvedValue('wrong');
      const { loader, element } = await reachCode();

      await turnOff(loader, '000000');

      expect(await errorsOf(loader)).toEqual([
        "That code isn't valid. Check your authenticator app and try again.",
      ]);
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Enter your code');
      const input = await loader.getHarness(MatInputHarness);
      expect(await (await input.host()).isFocused()).toBe(true);
    });

    it.each(['', '12345', 'abcdef'])('does not send the code %j', async (code) => {
      submitCode.mockClear();
      const { loader } = await reachCode();

      await turnOff(loader, code);

      expect(submitCode).not.toHaveBeenCalled();
      expect(await errorsOf(loader)).toEqual([
        'Enter the 6‑digit code from your authenticator app.',
      ]);
    });

    it('goes back to the first step with a notice when the grant expired', async () => {
      submitCode.mockResolvedValue('expired');
      reset.mockClear();
      const { loader, element } = await reachCode();

      await turnOff(loader, '000000');

      expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Your confirmation has expired. Start again.',
      );
      expect(reset).toHaveBeenCalledOnce();
    });

    it('goes back to the first step when turning off finds the grant expired', async () => {
      submitCode.mockResolvedValue('granted');
      disable.mockResolvedValue({ kind: 'expired' });
      const { loader, element } = await reachCode();

      await turnOff(loader, '123456');

      expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
    });

    it('shows the problem when turning off failed and stays on the step', async () => {
      submitCode.mockResolvedValue('granted');
      disable.mockResolvedValue({ kind: 'failed', problemCode: 'totp.notEnabled' });
      close.mockClear();
      const { loader, element } = await reachCode();

      await turnOff(loader, '123456');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Two-step verification is already off.',
      );
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Enter your code');
      expect(close).not.toHaveBeenCalled();
    });

    it('shows the problem of another code failure', async () => {
      submitCode.mockResolvedValue('error');
      const { loader, element } = await reachCode();

      await turnOff(loader, '123456');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Something went wrong. Try again.',
      );
    });
  });
});
