import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { beforeEach, describe, expect, it, type Mock, vi } from 'vitest';

import {
  CodeStepOutcome,
  GrantCeremony,
  PasskeyStepOutcome,
} from '../../../../shared/grant-ceremony/grant-ceremony';
import {
  EmailChange,
  EmailChangeConfirmation,
  EmailChangeRequest,
  EmailChangeResend,
} from '../email-change';
import { ChangeEmailDialog } from './change-email-dialog';

const minute = 60_000;

function requested(secondsUntilResend: number): EmailChangeRequest {
  return {
    kind: 'requested',
    resendAvailableAt: new Date(Date.now() + secondsUntilResend * 1000),
    expiresAt: new Date(Date.now() + 15 * minute),
  };
}

describe('ChangeEmailDialog', () => {
  let close: Mock<(result: boolean) => void>;
  let prepare: Mock<(action: string) => void>;
  let reset: Mock<() => void>;
  let start: Mock<(action: string) => Promise<PasskeyStepOutcome>>;
  let submitCode: Mock<(code: string) => Promise<CodeStepOutcome>>;
  let request: Mock<(grantId: string, email: string) => Promise<EmailChangeRequest>>;
  let resend: Mock<() => Promise<EmailChangeResend>>;
  let confirm: Mock<(code: string) => Promise<EmailChangeConfirmation>>;
  let cancel: Mock<() => Promise<void>>;

  beforeEach(() => {
    close = vi.fn();
    prepare = vi.fn();
    reset = vi.fn();
    start = vi.fn(() => Promise.resolve('granted'));
    submitCode = vi.fn(() => Promise.resolve('granted'));
    request = vi.fn(() => Promise.resolve(requested(60)));
    resend = vi.fn(() => Promise.resolve({ ...requested(60), kind: 'sent' } as EmailChangeResend));
    confirm = vi.fn(() => Promise.resolve({ kind: 'changed' }));
    cancel = vi.fn(() => Promise.resolve());
  });

  async function render(): Promise<{
    fixture: ComponentFixture<ChangeEmailDialog>;
    loader: HarnessLoader;
    element: HTMLElement;
  }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close, disableClose: false } },
        { provide: EmailChange, useValue: { request, resend, confirm, cancel } },
      ],
    });
    TestBed.overrideComponent(ChangeEmailDialog, {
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
              attemptsRemaining: signal(null),
            },
          },
        ],
      },
    });
    const fixture = TestBed.createComponent(ChangeEmailDialog);
    await fixture.whenStable();

    return {
      fixture,
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  async function press(loader: HarnessLoader, text: string): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text }))).click();
  }

  async function type(loader: HarnessLoader, value: string): Promise<void> {
    await (await loader.getHarness(MatInputHarness)).setValue(value);
  }

  async function reachAddress(): Promise<Awaited<ReturnType<typeof render>>> {
    const rendered = await render();
    await press(rendered.loader, 'Confirm with passkey');

    return rendered;
  }

  async function reachVerify(): Promise<Awaited<ReturnType<typeof render>>> {
    const rendered = await reachAddress();
    await type(rendered.loader, 'new@example.test');
    await press(rendered.loader, 'Send code');

    return rendered;
  }

  function title(element: HTMLElement): string | undefined {
    return element.querySelector('h2')?.textContent.trim();
  }

  function alert(element: HTMLElement): string | undefined {
    return element.querySelector('[role="alert"]')?.textContent.trim();
  }

  describe('confirm it is you', () => {
    it('starts with the passkey step of three and prepares the e-mail grant', async () => {
      const { element } = await render();

      expect(title(element)).toBe("Confirm it's you");
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 3');
      expect(prepare).toHaveBeenCalledWith('email.change', undefined);
    });

    it('closes without a change on Cancel', async () => {
      const { loader } = await render();

      await press(loader, 'Cancel');

      expect(close).toHaveBeenCalledExactlyOnceWith(false);
    });

    it('shows the passkey outcome and stays on the step', async () => {
      start.mockResolvedValue('cancelled');
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(alert(element)).toBe(
        'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.',
      );
      expect(title(element)).toBe("Confirm it's you");
    });

    it('asks for the authenticator code when the account has one, still in step one', async () => {
      start.mockResolvedValue('codeRequired');
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(title(element)).toBe("Confirm it's you");
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 3');

      await type(loader, '123456');
      await press(loader, 'Continue');

      expect(submitCode).toHaveBeenCalledWith('123456');
      expect(title(element)).toBe('New e-mail address');
    });
  });

  describe('new address', () => {
    it('moves to the address step and focuses its heading', async () => {
      const { element } = await reachAddress();

      expect(title(element)).toBe('New e-mail address');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 3');
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(element.querySelector('h2'));
      });
    });

    it.each(['', 'nope', 'a@@b'])('shows the error on the field for %j', async (value) => {
      const { loader } = await reachAddress();

      await type(loader, value);
      await press(loader, 'Send code');

      expect(await (await loader.getHarness(MatFormFieldHarness)).getTextErrors()).toEqual([
        'Enter a valid e-mail address.',
      ]);
      expect(request).not.toHaveBeenCalled();
    });

    it('sends the trimmed address with the grant', async () => {
      const { loader } = await reachAddress();

      await type(loader, '  new@example.test ');
      await press(loader, 'Send code');

      expect(request).toHaveBeenCalledExactlyOnceWith('grant-1', 'new@example.test');
    });

    it('shows the server rejection on the field and keeps the step', async () => {
      request.mockResolvedValue({
        kind: 'addressRejected',
        problemCode: 'emailChange.sameAddress',
      });
      const { loader, element } = await reachAddress();

      await type(loader, 'ana@example.test');
      await press(loader, 'Send code');

      expect(await (await loader.getHarness(MatFormFieldHarness)).getTextErrors()).toEqual([
        "That's already your e-mail address. Enter a different one.",
      ]);
      expect(title(element)).toBe('New e-mail address');
    });

    it('goes back to the first step when the grant expired', async () => {
      request.mockResolvedValue({ kind: 'expired' });
      const { loader, element } = await reachAddress();

      await type(loader, 'new@example.test');
      await press(loader, 'Send code');

      expect(title(element)).toBe("Confirm it's you");
      expect(alert(element)).toBe('Your confirmation has expired. Start again.');
      expect(reset).toHaveBeenCalled();
    });

    it('shows the rate limit notice', async () => {
      request.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 90 });
      const { loader, element } = await reachAddress();

      await type(loader, 'new@example.test');
      await press(loader, 'Send code');

      expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain('1:30');
      expect(title(element)).toBe('New e-mail address');
    });

    it('shows another failure as an alert', async () => {
      request.mockResolvedValue({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
      const { loader, element } = await reachAddress();

      await type(loader, 'new@example.test');
      await press(loader, 'Send code');

      expect(alert(element)).toBe('The service is unavailable right now. Try again soon.');
    });
  });

  describe('check your new address', () => {
    it('shows the neutral copy, the code field and the resend countdown', async () => {
      request.mockResolvedValue(requested(42));
      const { element, loader } = await reachVerify();

      expect(title(element)).toBe('Check your new address');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 3 of 3');
      expect(element.textContent).toContain(
        'If this address can be used, we sent a 6‑digit code to it. It expires in 15 minutes.',
      );
      expect(element.textContent).toMatch(/Send a new code in 0:4\d/u);
      expect(
        await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Send a new code' })),
      ).toHaveLength(0);
    });

    it('moves focus to the step heading', async () => {
      const { element } = await reachVerify();

      await vi.waitFor(() => {
        expect(document.activeElement).toBe(element.querySelector('h2'));
      });
    });

    it('confirms the code without spaces and closes with a change', async () => {
      const { loader } = await reachVerify();

      await type(loader, '042 917');
      await press(loader, 'Confirm');

      expect(confirm).toHaveBeenCalledExactlyOnceWith('042917');
      expect(close).toHaveBeenCalledExactlyOnceWith(true);
    });

    it.each(['', '12345', 'abcdef'])('does not send the code %j', async (code) => {
      const { loader } = await reachVerify();

      await type(loader, code);
      await press(loader, 'Confirm');

      expect(confirm).not.toHaveBeenCalled();
      expect(await (await loader.getHarness(MatFormFieldHarness)).getTextErrors()).toEqual([
        'Enter the 6‑digit code we sent to your new address.',
      ]);
    });

    it('shows a generic message on the field after a code that did not work', async () => {
      confirm.mockResolvedValue({ kind: 'codeInvalid' });
      const { loader, element } = await reachVerify();

      await type(loader, '111111');
      await press(loader, 'Confirm');

      expect(await (await loader.getHarness(MatFormFieldHarness)).getTextErrors()).toEqual([
        "That code didn't work. Check it, or ask for a new one.",
      ]);
      expect(title(element)).toBe('Check your new address');
      expect(close).not.toHaveBeenCalled();
    });

    it('explains that the address is no longer available and starts over', async () => {
      confirm.mockResolvedValue({ kind: 'unavailable' });
      const { loader, element } = await reachVerify();

      await type(loader, '042917');
      await press(loader, 'Confirm');

      expect(title(element)).toBe("Confirm it's you");
      expect(alert(element)).toBe(
        'That address is no longer available. Start again with a different one.',
      );
    });

    it('shows the countdown notice on a rate limit', async () => {
      confirm.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 120 });
      const { loader, element } = await reachVerify();

      await type(loader, '042917');
      await press(loader, 'Confirm');

      expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain('2:00');
    });

    it('offers a new code once the countdown is over and announces it neutrally', async () => {
      request.mockResolvedValue(requested(0));
      const { loader, element } = await reachVerify();

      await press(loader, 'Send a new code');

      expect(resend).toHaveBeenCalledOnce();
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
        'If this address can be used, a new code is on its way.',
      );
      expect(element.textContent).toMatch(/Send a new code in (0:5\d|1:0[01])/u);
    });

    it('starts over when the resend finds nothing pending', async () => {
      request.mockResolvedValue(requested(0));
      resend.mockResolvedValue({ kind: 'notPending' });
      const { loader, element } = await reachVerify();

      await press(loader, 'Send a new code');

      expect(title(element)).toBe("Confirm it's you");
      expect(alert(element)).toBe('Your e-mail change expired. Start again.');
    });

    it('shows the countdown notice when the resend is limited', async () => {
      request.mockResolvedValue(requested(0));
      resend.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 40 });
      const { loader, element } = await reachVerify();

      await press(loader, 'Send a new code');

      expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain('0:40');
    });

    it('closes without a change on Cancel change and cancels the pending change', async () => {
      const { fixture, loader } = await reachVerify();

      await press(loader, 'Cancel change');
      fixture.destroy();

      expect(close).toHaveBeenCalledExactlyOnceWith(false);
      expect(cancel).toHaveBeenCalledOnce();
    });
  });

  describe('leaving the dialog', () => {
    it('cancels a pending change when the dialog goes away, for example on Escape', async () => {
      const { fixture } = await reachVerify();

      fixture.destroy();

      expect(cancel).toHaveBeenCalledOnce();
    });

    it('keeps a confirmed change', async () => {
      const { fixture, loader } = await reachVerify();

      await type(loader, '042917');
      await press(loader, 'Confirm');
      fixture.destroy();

      expect(cancel).not.toHaveBeenCalled();
    });

    it('has nothing to cancel before a code was requested', async () => {
      const { fixture } = await reachAddress();

      fixture.destroy();

      expect(cancel).not.toHaveBeenCalled();
    });
  });
});
