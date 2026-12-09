import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatCheckboxHarness } from '@angular/material/checkbox/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { describe, expect, it, vi } from 'vitest';

import { AccountSecurity } from '../account-security';
import {
  CodeStepOutcome,
  GrantCeremony,
  PasskeyStepOutcome,
} from '../../../../shared/grant-ceremony/grant-ceremony';
import {
  RecoveryKeyAcknowledgment,
  RecoveryKeyManagement,
  RecoveryKeyRegeneration,
} from '../recovery-key-management';
import { RegenerateRecoveryKeyDialog } from './regenerate-recovery-key-dialog';

describe('RegenerateRecoveryKeyDialog', () => {
  const close = vi.fn<(result: boolean) => void>();
  const prepare = vi.fn<(action: string) => void>();
  const reset = vi.fn<() => void>();
  const start = vi.fn<(action: string) => Promise<PasskeyStepOutcome>>();
  const submitCode = vi.fn<(code: string) => Promise<CodeStepOutcome>>();
  const regenerate = vi.fn<(grantId: string) => Promise<RecoveryKeyRegeneration>>();
  const acknowledge = vi.fn<() => Promise<RecoveryKeyAcknowledgment>>();
  const newKey = ['ABCD', 'EFGH', 'JKMN', 'PQRS', 'TVWX', 'YZ01', '2345', '6789'].join('');

  async function render(
    options: { totpEnabled?: boolean; attempts?: number | null } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    attempts: WritableSignal<number | null>;
    dialogRef: { close: typeof close; disableClose: boolean };
  }> {
    const attempts = signal(options.attempts ?? null);
    const dialogRef = { close, disableClose: false };
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: RecoveryKeyManagement, useValue: { regenerate, acknowledge } },
        {
          provide: AccountSecurity,
          useValue: { summary: signal({ totpEnabled: options.totpEnabled ?? false }) },
        },
      ],
    });
    TestBed.overrideComponent(RegenerateRecoveryKeyDialog, {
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
              problemCode: signal('problem.generic'),
              attemptsRemaining: attempts,
            },
          },
        ],
      },
    });
    const fixture = TestBed.createComponent(RegenerateRecoveryKeyDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      attempts,
      dialogRef,
    };
  }

  async function press(loader: HarnessLoader, text: string): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text }))).click();
  }

  async function reachCode(
    options: { attempts?: number | null } = {},
  ): Promise<Awaited<ReturnType<typeof render>>> {
    start.mockResolvedValue('codeRequired');
    const rendered = await render({ totpEnabled: true, ...options });
    await press(rendered.loader, 'Confirm with passkey');

    return rendered;
  }

  async function generateWithCode(loader: HarnessLoader, code: string): Promise<void> {
    await (await loader.getHarness(MatInputHarness)).setValue(code);
    await press(loader, 'Generate new key');
  }

  async function reachKey(): Promise<Awaited<ReturnType<typeof render>>> {
    start.mockResolvedValue('granted');
    regenerate.mockResolvedValue({ kind: 'created', recoveryKey: newKey });
    const rendered = await render();
    await press(rendered.loader, 'Confirm with passkey');

    return rendered;
  }

  it('starts with the passkey step of two when two-step verification is off', async () => {
    const { element } = await render();

    expect(element.querySelector('h2')?.textContent.trim()).toBe('Generate a new recovery key');
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 2');
    expect(prepare).toHaveBeenCalledWith('recoveryKey.regenerate', undefined);
  });

  it('counts three steps when two-step verification is on', async () => {
    const { element } = await render({ totpEnabled: true });

    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 3');
  });

  it('closes without a change on Cancel', async () => {
    close.mockClear();
    const { loader } = await render();

    await press(loader, 'Cancel');

    expect(close).toHaveBeenCalledExactlyOnceWith(false);
  });

  it.each([
    ['cancelled', 'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.'],
    ['unsupported', "This browser can't use passkeys. Use a current browser or device."],
    ['failed', "We couldn't confirm it's you. Start again."],
  ] as const)('shows the %s passkey outcome and stays on the step', async (outcome, message) => {
    start.mockResolvedValue(outcome);
    const { loader, element } = await render();

    await press(loader, 'Confirm with passkey');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(message);
    expect(element.querySelector('h2')?.textContent.trim()).toBe('Generate a new recovery key');
  });

  describe('code step', () => {
    it('asks for the code with the attempts left', async () => {
      const { element } = await reachCode({ attempts: 2 });

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Enter your code');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 3');
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('2 attempts left');
    });

    it('generates the key after a correct code', async () => {
      submitCode.mockResolvedValue('granted');
      regenerate.mockResolvedValue({ kind: 'created', recoveryKey: newKey });
      const { loader, element } = await reachCode();

      await generateWithCode(loader, '123456');

      expect(regenerate).toHaveBeenCalledWith('grant-1');
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Save your new recovery key');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 3 of 3');
    });

    it('keeps the step after a wrong code and focuses the field', async () => {
      submitCode.mockResolvedValue('wrong');
      const { loader } = await reachCode();

      await generateWithCode(loader, '000000');

      expect(await (await loader.getHarness(MatFormFieldHarness)).getTextErrors()).toEqual([
        "That code isn't valid. Check your authenticator app and try again.",
      ]);
      const input = await loader.getHarness(MatInputHarness);
      expect(await (await input.host()).isFocused()).toBe(true);
    });

    it.each(['', '12345', 'abcdef'])('does not send the code %j', async (code) => {
      submitCode.mockClear();
      const { loader } = await reachCode();

      await generateWithCode(loader, code);

      expect(submitCode).not.toHaveBeenCalled();
    });

    it('goes back to the first step with a notice when the grant expired', async () => {
      submitCode.mockResolvedValue('expired');
      reset.mockClear();
      const { loader, element } = await reachCode();

      await generateWithCode(loader, '000000');

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Generate a new recovery key');
      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Your confirmation has expired. Start again.',
      );
      expect(reset).toHaveBeenCalledOnce();
    });
  });

  describe('regeneration', () => {
    it('goes back to the first step when the grant expired', async () => {
      start.mockResolvedValue('granted');
      regenerate.mockResolvedValue({ kind: 'expired' });
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Generate a new recovery key');
      expect(element.querySelector('[role="alert"]')).not.toBeNull();
    });

    it('shows the problem when generating failed', async () => {
      start.mockResolvedValue('granted');
      regenerate.mockResolvedValue({ kind: 'failed', problemCode: 'problem.generic' });
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Something went wrong. Try again.',
      );
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Generate a new recovery key');
    });
  });

  describe('key step', () => {
    it('shows the key, blocks dismissal and keeps Done disabled until saved', async () => {
      const { loader, element, dialogRef } = await reachKey();

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Save your new recovery key');
      expect(element.querySelector('app-recovery-key-display')?.textContent).toContain(
        newKey.slice(0, 4),
      );
      expect(dialogRef.disableClose).toBe(true);
      const done = await loader.getHarness(MatButtonHarness.with({ text: 'Done' }));
      expect(await done.isDisabled()).toBe(true);
    });

    it('acknowledges and closes with a change after the checkbox and Done', async () => {
      acknowledge.mockResolvedValue({ kind: 'saved' });
      close.mockClear();
      const { loader } = await reachKey();

      await (await loader.getHarness(MatCheckboxHarness)).check();
      await press(loader, 'Done');

      expect(acknowledge).toHaveBeenCalledOnce();
      expect(close).toHaveBeenCalledExactlyOnceWith(true);
    });

    it('shows the problem and stays open when acknowledging failed', async () => {
      acknowledge.mockResolvedValue({ kind: 'failed', problemCode: 'problem.generic' });
      close.mockClear();
      const { loader, element } = await reachKey();

      await (await loader.getHarness(MatCheckboxHarness)).check();
      await press(loader, 'Done');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Something went wrong. Try again.',
      );
      expect(close).not.toHaveBeenCalled();
    });

    it('closes with a change on Close without saving, without acknowledging', async () => {
      acknowledge.mockClear();
      close.mockClear();
      const { loader } = await reachKey();

      await press(loader, 'Close without saving');

      expect(acknowledge).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledExactlyOnceWith(true);
    });
  });
});
