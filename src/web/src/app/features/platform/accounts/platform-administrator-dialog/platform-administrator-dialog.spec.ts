import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatInputHarness } from '@angular/material/input/testing';
import { describe, expect, it, vi } from 'vitest';

import { PlatformAccountDetailResponse } from '../../../../api/generated/model';
import {
  CodeStepOutcome,
  GrantCeremony,
  PasskeyStepOutcome,
} from '../../../../shared/grant-ceremony/grant-ceremony';
import { AccountSecurity } from '../../../accounts/security/account-security';
import { AccountDialogData } from '../account-dialog';
import { AdministratorChangeOutcome, PlatformAccounts } from '../platform-accounts';
import { PlatformAdministratorDialog } from './platform-administrator-dialog';

describe('PlatformAdministratorDialog', () => {
  const close = vi.fn<(result?: unknown) => void>();
  const prepare = vi.fn<(action: string, resourceId?: string) => void>();
  const reset = vi.fn<() => void>();
  const start = vi.fn<(action: string, resourceId?: string) => Promise<PasskeyStepOutcome>>();
  const submitCode = vi.fn<(code: string) => Promise<CodeStepOutcome>>();
  const grantAdministrator = vi.fn<PlatformAccounts['grantAdministrator']>();
  const revokeAdministrator = vi.fn<PlatformAccounts['revokeAdministrator']>();
  const account: PlatformAccountDetailResponse = {
    accountId: 'a1',
    name: 'Carla Dias',
    email: 'carla@example.test',
    status: 'active',
    createdAt: '2026-12-03T10:00:00Z',
    lastAccessAt: null,
    isPlatformAdministrator: false,
    activeSessionCount: '1',
    isSelf: false,
    version: '7',
    photoVersion: null,
  };
  const changed: AdministratorChangeOutcome = {
    kind: 'changed',
    account: { ...account, isPlatformAdministrator: true, version: '8' },
  };

  async function render(
    options: { target?: PlatformAccountDetailResponse; totpEnabled?: boolean } = {},
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    const data: AccountDialogData = { account: options.target ?? account };
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: PlatformAccounts, useValue: { grantAdministrator, revokeAdministrator } },
        {
          provide: AccountSecurity,
          useValue: { summary: signal({ totpEnabled: options.totpEnabled ?? false }) },
        },
      ],
    });
    TestBed.overrideComponent(PlatformAdministratorDialog, {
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
    const fixture = TestBed.createComponent(PlatformAdministratorDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  async function press(loader: HarnessLoader, text: string): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text }))).click();
  }

  async function reachCode(totpEnabled = true): Promise<Awaited<ReturnType<typeof render>>> {
    start.mockResolvedValue('codeRequired');
    const rendered = await render({ totpEnabled });
    await press(rendered.loader, 'Confirm with passkey');

    return rendered;
  }

  async function confirmCode(loader: HarnessLoader, code: string): Promise<void> {
    await (await loader.getHarness(MatInputHarness)).setValue(code);
    await press(loader, 'Confirm');
  }

  describe('making a platform administrator', () => {
    it('names the person and explains the effect', async () => {
      const { element } = await render();

      expect(element.querySelector('h2')?.textContent.trim()).toBe(
        'Make Carla Dias a platform administrator?',
      );
      expect(element.textContent).toContain('manage every organization and account');
      expect(element.textContent).toContain('we tell them by e-mail');
    });

    it('announces the saving state while the passkey step runs', async () => {
      start.mockReturnValue(new Promise<PasskeyStepOutcome>(() => undefined));
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(element.querySelector('[role="status"]')?.textContent).toContain('Saving…');
    });

    it('prepares a grant bound to the target account', async () => {
      await render();

      expect(prepare).toHaveBeenLastCalledWith('platformAdministrator.grant', 'a1');
    });

    it('grants with the grant id and the loaded version after the passkey alone', async () => {
      start.mockResolvedValue('granted');
      grantAdministrator.mockResolvedValue(changed);
      close.mockClear();
      const { loader } = await render();

      await press(loader, 'Confirm with passkey');

      expect(start).toHaveBeenCalledWith('platformAdministrator.grant', 'a1');
      expect(grantAdministrator).toHaveBeenCalledExactlyOnceWith('a1', 'grant-1', '7');
      expect(revokeAdministrator).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledExactlyOnceWith(changed);
    });

    it('hides the step progress when only the passkey is needed', async () => {
      const { element } = await render({ totpEnabled: false });

      expect(element.querySelector('app-step-progress')).toBeNull();
    });

    it('shows two steps when the actor has two-step verification', async () => {
      const { element } = await render({ totpEnabled: true });

      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 2');
    });

    it('asks for the code of the actor and grants after a correct one', async () => {
      submitCode.mockResolvedValue('granted');
      grantAdministrator.mockResolvedValue(changed);
      close.mockClear();
      const { loader, element } = await reachCode();

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Enter your code');
      expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 2');

      await confirmCode(loader, '123 456');

      expect(submitCode).toHaveBeenCalledWith('123 456');
      expect(grantAdministrator).toHaveBeenCalledWith('a1', 'grant-1', '7');
      expect(close).toHaveBeenCalledExactlyOnceWith(changed);
    });

    it('goes back to the first step when the code attempts are exhausted', async () => {
      submitCode.mockResolvedValue('expired');
      const { loader, element } = await reachCode();

      await confirmCode(loader, '000000');

      expect(element.querySelector('h2')?.textContent.trim()).toBe(
        'Make Carla Dias a platform administrator?',
      );
      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Your confirmation has expired. Start again.',
      );
    });
  });

  describe('removing a platform administrator', () => {
    const administrator: PlatformAccountDetailResponse = {
      ...account,
      isPlatformAdministrator: true,
    };

    it('names the person and explains the effect', async () => {
      const { element } = await render({ target: administrator });

      expect(element.querySelector('h2')?.textContent.trim()).toBe(
        'Remove platform administrator from Carla Dias?',
      );
      expect(element.textContent).toContain('loses access to the platform pages');
    });

    it('revokes with a grant bound to the revoke action and the target account', async () => {
      start.mockResolvedValue('granted');
      revokeAdministrator.mockResolvedValue({
        kind: 'changed',
        account: { ...administrator, isPlatformAdministrator: false, version: '8' },
      });
      close.mockClear();
      const { loader } = await render({ target: administrator });

      await press(loader, 'Confirm with passkey');

      expect(prepare).toHaveBeenLastCalledWith('platformAdministrator.revoke', 'a1');
      expect(start).toHaveBeenCalledWith('platformAdministrator.revoke', 'a1');
      expect(revokeAdministrator).toHaveBeenCalledExactlyOnceWith('a1', 'grant-1', '7');
      expect(grantAdministrator).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledOnce();
    });
  });

  describe('when nothing changes', () => {
    it.each([
      [
        'cancelled',
        'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.',
      ],
      ['unsupported', "This browser can't use passkeys. Use a current browser or device."],
      ['failed', "We couldn't confirm it's you. Start again."],
    ] as const)('shows the %s passkey outcome and calls nothing', async (outcome, message) => {
      start.mockResolvedValue(outcome);
      grantAdministrator.mockClear();
      close.mockClear();
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(message);
      expect(grantAdministrator).not.toHaveBeenCalled();
      expect(close).not.toHaveBeenCalled();
    });

    it('closes without a result on Cancel', async () => {
      close.mockClear();
      const { loader } = await render();

      await press(loader, 'Cancel');

      expect(close).toHaveBeenCalledExactlyOnceWith();
    });

    it('starts over with a notice when the grant is no longer valid', async () => {
      start.mockResolvedValue('granted');
      grantAdministrator.mockResolvedValue({ kind: 'grantExpired' });
      reset.mockClear();
      close.mockClear();
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(reset).toHaveBeenCalledOnce();
      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'Your confirmation has expired. Start again.',
      );
      expect(close).not.toHaveBeenCalled();
    });
  });

  describe('when the change is refused', () => {
    async function refuse(
      outcome: AdministratorChangeOutcome,
    ): Promise<Awaited<ReturnType<typeof render>>> {
      start.mockResolvedValue('granted');
      grantAdministrator.mockResolvedValue(outcome);
      close.mockClear();
      const rendered = await render();
      await press(rendered.loader, 'Confirm with passkey');

      return rendered;
    }

    it('closes as stale when the account changed meanwhile', async () => {
      await refuse({ kind: 'versionMismatch' });

      expect(close).toHaveBeenCalledExactlyOnceWith({ kind: 'stale' });
    });

    it.each(['forbidden', 'notFound'] as const)('closes as %s', async (kind) => {
      await refuse({ kind });

      expect(close).toHaveBeenCalledExactlyOnceWith({ kind });
    });

    it('shows the last administrator refusal as an alert and stays open', async () => {
      const { element } = await refuse({
        kind: 'failed',
        problemCode: 'account.lastPlatformAdministrator',
      });

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'The platform needs at least one active platform administrator. Make someone else a platform administrator first.',
      );
      expect(close).not.toHaveBeenCalled();
    });

    it('shows the rate limit countdown and disables the passkey button', async () => {
      const { loader, element } = await refuse({ kind: 'rateLimited', retryAfterSeconds: 30 });

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
      expect(
        await (
          await loader.getHarness(MatButtonHarness.with({ text: 'Confirm with passkey' }))
        ).isDisabled(),
      ).toBe(true);
      expect(close).not.toHaveBeenCalled();
    });
  });
});
