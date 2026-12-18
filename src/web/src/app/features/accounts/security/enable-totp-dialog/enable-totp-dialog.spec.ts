import { Clipboard } from '@angular/cdk/clipboard';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { describe, expect, it, vi } from 'vitest';

import { TotpEnrollmentResponse } from '../../../../api/generated/model';
import { PRODUCT_NAME } from '../../../../core/brand/product-name';
import { ProblemCode } from '../../../../core/http/problem-messages';
import {
  GrantCeremony,
  PasskeyStepOutcome,
} from '../../../../shared/grant-ceremony/grant-ceremony';
import { EnrollmentConfirmation, EnrollmentStart, TotpManagement } from '../totp-management';
import { EnableTotpDialog } from './enable-totp-dialog';

const svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1 1"></svg>';
const enrollment: TotpEnrollmentResponse = {
  qrCode: `data:image/svg+xml;base64,${btoa(svg)}`,
  manualKey: 'ABCD EFGH IJKL MNOP QRST UVWX YZ23 4567',
  issuer: PRODUCT_NAME.display,
  accountLabel: 'installer@example.test',
};

describe('EnableTotpDialog', () => {
  const close = vi.fn<(result: boolean) => void>();
  const copy = vi.fn<(text: string) => boolean>();
  const prepare = vi.fn<(action: string) => void>();
  const reset = vi.fn<() => void>();
  const start = vi.fn<(action: string) => Promise<PasskeyStepOutcome>>();
  const startEnrollment = vi.fn<(grantId: string) => Promise<EnrollmentStart>>();
  const confirmEnrollment =
    vi.fn<(grantId: string, code: string) => Promise<EnrollmentConfirmation>>();

  async function render(problemCode: ProblemCode = 'problem.generic'): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<EnableTotpDialog>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: Clipboard, useValue: { copy } },
        { provide: TotpManagement, useValue: { startEnrollment, confirmEnrollment } },
      ],
    });
    TestBed.overrideComponent(EnableTotpDialog, {
      set: {
        providers: [
          {
            provide: GrantCeremony,
            useValue: {
              prepare,
              reset,
              start,
              grantId: signal('grant-1'),
              problemCode: signal(problemCode),
            },
          },
        ],
      },
    });
    const fixture = TestBed.createComponent(EnableTotpDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
    };
  }

  async function press(loader: HarnessLoader, text: string): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text }))).click();
  }

  async function reachScan(): Promise<ReturnType<typeof render>> {
    start.mockResolvedValue('granted');
    startEnrollment.mockResolvedValue({ kind: 'started', enrollment });
    const rendered = await render();
    await press(rendered.loader, 'Use passkey');

    return Promise.resolve(rendered);
  }

  async function turnOn(loader: HarnessLoader, code: string): Promise<void> {
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue(code);
    await press(loader, 'Turn on');
  }

  async function errorsOf(loader: HarnessLoader): Promise<string[]> {
    return (await loader.getHarness(MatFormFieldHarness)).getTextErrors();
  }

  it('starts with the passkey step and prepares the grant', async () => {
    const { element } = await render();

    expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 3');
    expect(element.textContent).toContain('Use your passkey to turn on two-step verification.');
    expect(prepare).toHaveBeenCalledWith('totp.enable');
    expect(element.querySelector('img')).toBeNull();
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
      expect(startEnrollment).not.toHaveBeenCalled();
      const button = await loader.getHarness(MatButtonHarness.with({ text: 'Use passkey' }));
      expect(await button.isDisabled()).toBe(false);
    });

    it('shows the problem of a ceremony that could not start', async () => {
      start.mockResolvedValue('error');
      const { loader, element } = await render('totp.alreadyEnabled');

      await press(loader, 'Use passkey');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Two-step verification is already on.',
      );
    });

    it('closes without a change on Cancel', async () => {
      const { loader } = await render();

      await press(loader, 'Cancel');

      expect(close).toHaveBeenCalledExactlyOnceWith(false);
    });
  });

  describe('scan step', () => {
    it('shows the QR code, the key in groups of four, the issuer and the account', async () => {
      const { element } = await reachScan();

      expect(startEnrollment).toHaveBeenCalledWith('grant-1');
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Scan the QR code');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 3');
      const groups = Array.from(element.querySelectorAll('p.font-mono span')).map((group) =>
        group.textContent.trim(),
      );
      expect(groups).toEqual(['ABCD', 'EFGH', 'IJKL', 'MNOP', 'QRST', 'UVWX', 'YZ23', '4567']);
      expect(element.textContent).toContain('Account: installer@example.test');
    });

    it('shows no code error until a submit was tried', async () => {
      const { loader } = await reachScan();
      const input = await loader.getHarness(MatInputHarness);

      await input.setValue('12');
      await input.blur();

      expect(await errorsOf(loader)).toEqual([]);

      await press(loader, 'Turn on');

      expect(await errorsOf(loader)).toEqual([
        'Enter the 6‑digit code from your authenticator app.',
      ]);
    });

    it('keeps the SVG data URI on the image', async () => {
      const { element } = await reachScan();

      const image = element.querySelector('img');

      expect(image?.getAttribute('src')).toBe(enrollment.qrCode);
      expect(image?.getAttribute('alt')).toBe('QR code for your authenticator app');
    });

    it('copies the key without spaces and says so', async () => {
      copy.mockReturnValue(true);
      const { loader, element } = await reachScan();

      await press(loader, 'Copy key');

      expect(copy).toHaveBeenCalledExactlyOnceWith('ABCDEFGHIJKLMNOPQRSTUVWXYZ234567');
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Key copied.');
    });

    it('says nothing when the copy fails', async () => {
      copy.mockReturnValue(false);
      const { loader, element } = await reachScan();

      await press(loader, 'Copy key');

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
    });

    it('shows the problem when the enrollment could not start', async () => {
      start.mockResolvedValue('granted');
      startEnrollment.mockResolvedValue({ kind: 'failed', problemCode: 'totp.alreadyEnabled' });
      const { loader, element } = await render();

      await press(loader, 'Use passkey');

      expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Two-step verification is already on.',
      );
    });

    it('turns on with a correct code and shows the last step', async () => {
      confirmEnrollment.mockResolvedValue({ kind: 'enabled' });
      const { loader, element } = await reachScan();

      await turnOn(loader, '123 456');

      expect(confirmEnrollment).toHaveBeenCalledWith('grant-1', '123 456');
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Two-step verification is on');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 3 of 3');
      expect(element.querySelector('img')).toBeNull();
      expect(element.querySelector('p.font-mono')).toBeNull();
    });

    it('closes with a change on Done', async () => {
      confirmEnrollment.mockResolvedValue({ kind: 'enabled' });
      const { loader } = await reachScan();
      await turnOn(loader, '123456');
      close.mockClear();

      await press(loader, 'Done');

      expect(close).toHaveBeenCalledExactlyOnceWith(true);
    });

    it('keeps the step and the secret after a wrong code', async () => {
      confirmEnrollment.mockResolvedValue({ kind: 'wrong' });
      const { loader, element } = await reachScan();

      await turnOn(loader, '000000');

      expect(await errorsOf(loader)).toEqual([
        "That code isn't valid. Check your authenticator app and try again.",
      ]);
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Scan the QR code');
      expect(element.querySelector('img')).not.toBeNull();
      const input = await loader.getHarness(MatInputHarness);
      expect(await (await input.host()).isFocused()).toBe(true);
    });

    it.each(['', '12345', 'abcdef'])('does not send the code %j', async (code) => {
      confirmEnrollment.mockClear();
      const { loader } = await reachScan();

      await turnOn(loader, code);

      expect(confirmEnrollment).not.toHaveBeenCalled();
      expect(await errorsOf(loader)).toEqual([
        'Enter the 6‑digit code from your authenticator app.',
      ]);
    });

    it('goes back to the first step with a notice and no secret when the grant expired', async () => {
      confirmEnrollment.mockResolvedValue({ kind: 'expired' });
      reset.mockClear();
      const { loader, element } = await reachScan();

      await turnOn(loader, '123456');

      expect(element.querySelector('h2')?.textContent.trim()).toBe("Confirm it's you");
      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Your confirmation has expired. Start again.',
      );
      expect(element.querySelector('img')).toBeNull();
      expect(element.querySelector('p.font-mono')).toBeNull();
      expect(reset).toHaveBeenCalledOnce();
    });

    it('shows the problem of another failure and keeps the step', async () => {
      confirmEnrollment.mockResolvedValue({ kind: 'failed', problemCode: 'rateLimit.exceeded' });
      const { loader, element } = await reachScan();

      await turnOn(loader, '123456');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Too many attempts. Try again later.',
      );
      expect(element.querySelector('h2')?.textContent.trim()).toBe('Scan the QR code');
    });

    it('closes without a change on Cancel', async () => {
      const { loader } = await reachScan();

      await press(loader, 'Cancel');

      expect(close).toHaveBeenLastCalledWith(false);
    });
  });
});
