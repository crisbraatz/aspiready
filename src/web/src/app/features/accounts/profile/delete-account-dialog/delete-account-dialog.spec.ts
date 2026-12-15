import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatInputHarness } from '@angular/material/input/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, type Mock, vi } from 'vitest';

import { LanguagePreference } from '../../../../core/language/language-preference';
import {
  CodeStepOutcome,
  GrantCeremony,
  PasskeyStepOutcome,
} from '../../../../shared/grant-ceremony/grant-ceremony';
import {
  AccountDeletion,
  AccountDeletionOutcome,
  DeletionBlocker,
  DeletionBlockersLoad,
} from '../account-deletion';
import { DeleteAccountDialog } from './delete-account-dialog';

const platformBlocker: DeletionBlocker = {
  kind: 'platformAdministrator',
  organizationId: null,
  organizationName: null,
  organizationStatus: null,
};

const activeOrganization: DeletionBlocker = {
  kind: 'organizationAdministrator',
  organizationId: 'o1',
  organizationName: 'Acme',
  organizationStatus: 'active',
};

describe('DeleteAccountDialog', () => {
  let close: Mock<(result?: unknown) => void>;
  let prepare: Mock<(action: string) => void>;
  let reset: Mock<() => void>;
  let start: Mock<(action: string) => Promise<PasskeyStepOutcome>>;
  let submitCode: Mock<(code: string) => Promise<CodeStepOutcome>>;
  let blockers: Mock<() => Promise<DeletionBlockersLoad>>;
  let remove: Mock<(grantId: string, email: string) => Promise<AccountDeletionOutcome>>;
  let openInLanguage: Mock<(code: string, url: string) => void>;

  beforeEach(() => {
    close = vi.fn();
    prepare = vi.fn();
    reset = vi.fn();
    start = vi.fn(() => Promise.resolve('granted'));
    submitCode = vi.fn(() => Promise.resolve('granted'));
    blockers = vi.fn(() => Promise.resolve({ kind: 'loaded', blockers: [] }));
    remove = vi.fn(() => Promise.resolve({ kind: 'deleted' }));
    openInLanguage = vi.fn();
  });

  async function render(): Promise<{
    fixture: ComponentFixture<DeleteAccountDialog>;
    loader: HarnessLoader;
    element: HTMLElement;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: MatDialogRef, useValue: { close, disableClose: false } },
        { provide: MAT_DIALOG_DATA, useValue: { email: 'Ana@Example.test' } },
        { provide: AccountDeletion, useValue: { blockers, delete: remove } },
        { provide: LanguagePreference, useValue: { openInLanguage } },
      ],
    });
    TestBed.overrideComponent(DeleteAccountDialog, {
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
    const fixture = TestBed.createComponent(DeleteAccountDialog);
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

  async function reachConfirmation(): Promise<Awaited<ReturnType<typeof render>>> {
    const rendered = await render();
    await press(rendered.loader, 'Confirm with passkey');

    return rendered;
  }

  function title(element: HTMLElement): string | undefined {
    return element.querySelector('h2')?.textContent.trim();
  }

  function alert(element: HTMLElement): string | undefined {
    return element.querySelector('[role="alert"]')?.textContent.trim();
  }

  async function deleteButton(loader: HarnessLoader): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text: 'Delete account' }));
  }

  describe('with blockers', () => {
    beforeEach(() => {
      blockers.mockResolvedValue({
        kind: 'loaded',
        blockers: [platformBlocker, activeOrganization],
      });
    });

    it('lists every blocker with its link and offers no way to continue', async () => {
      const { element, loader } = await render();

      expect(title(element)).toBe("You can't delete your account yet");
      const items = Array.from(element.querySelectorAll('li'));

      expect(items).toHaveLength(2);
      expect(items[0].textContent).toContain('You are the only platform administrator.');
      expect(items[0].querySelector('a')?.getAttribute('href')).toBe('/platform/accounts');
      expect(items[1].textContent).toContain('You are the only administrator of Acme.');
      expect(items[1].querySelector('a')?.getAttribute('href')).toBe('/organizations/o1/members');
      expect(
        await loader.getAllHarnesses(MatButtonHarness.with({ text: /passkey|Delete account/u })),
      ).toHaveLength(0);
      expect(prepare).toHaveBeenCalled();
      expect(start).not.toHaveBeenCalled();
    });

    it.each(['suspended', 'needsConfiguration'])(
      'links an organization that is %s to the organizations list',
      async (status) => {
        blockers.mockResolvedValue({
          kind: 'loaded',
          blockers: [{ ...activeOrganization, organizationStatus: status }],
        });
        const { element } = await render();

        expect(element.querySelector('li a')?.getAttribute('href')).toBe('/organizations');
      },
    );

    it('says so when the organization has no name yet', async () => {
      blockers.mockResolvedValue({
        kind: 'loaded',
        blockers: [
          {
            ...activeOrganization,
            organizationName: null,
            organizationStatus: 'needsConfiguration',
          },
        ],
      });
      const { element } = await render();

      expect(element.querySelector('li')?.textContent).toContain(
        "You are the only administrator of an organization that isn't named yet.",
      );
    });

    it('closes on Close', async () => {
      const { loader } = await render();

      await press(loader, 'Close');

      expect(close).toHaveBeenCalledOnce();
    });
  });

  describe('loading', () => {
    it('shows that it is checking while the blockers load', async () => {
      blockers.mockReturnValue(new Promise(() => undefined));
      const { element } = await render();

      expect(element.querySelector('[role="status"]')?.textContent).toContain(
        'Checking what this involves',
      );
    });

    it('offers to try again when the blockers cannot be loaded', async () => {
      blockers.mockResolvedValueOnce({ kind: 'failed' });
      const { element, loader } = await render();

      expect(alert(element)).toBe('Something went wrong. Try again.');

      await press(loader, 'Try again');

      expect(blockers).toHaveBeenCalledTimes(2);
      expect(element.querySelector('ul')?.textContent).toContain('Your name, e-mail address');
    });
  });

  describe('without blockers', () => {
    it('shows the consequences and the passkey step and prepares the grant', async () => {
      const { element } = await render();

      expect(title(element)).toBe('Delete account');
      expect(element.textContent).toContain('Your name, e-mail address and photo are erased.');
      expect(element.textContent).toContain("This can't be undone.");
      expect(prepare).toHaveBeenCalledWith('account.delete', undefined);
    });

    it('closes without deleting on Cancel', async () => {
      const { loader } = await render();

      await press(loader, 'Cancel');

      expect(close).toHaveBeenCalledOnce();
      expect(remove).not.toHaveBeenCalled();
    });

    it('shows the passkey outcome and stays on the step', async () => {
      start.mockResolvedValue('cancelled');
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');

      expect(alert(element)).toBe(
        'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.',
      );
      expect(title(element)).toBe('Delete account');
    });

    it('asks for the authenticator code when the account has one', async () => {
      start.mockResolvedValue('codeRequired');
      const { loader, element } = await render();

      await press(loader, 'Confirm with passkey');
      await type(loader, '123456');
      await press(loader, 'Continue');

      expect(submitCode).toHaveBeenCalledWith('123456');
      expect(title(element)).toBe('Confirm the deletion');
    });
  });

  describe('typed e-mail', () => {
    it('moves to the confirmation, focuses its heading and keeps the button disabled', async () => {
      const { element, loader } = await reachConfirmation();

      expect(title(element)).toBe('Confirm the deletion');
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(element.querySelector('h2'));
      });
      expect(element.querySelector('mat-hint')?.textContent).toBe('Ana@Example.test');
      expect(await (await deleteButton(loader)).isDisabled()).toBe(true);
    });

    it.each(['', 'ana@example', 'other@example.test', 'ana@example.test.x'])(
      'keeps the button disabled for %j',
      async (value) => {
        const { loader } = await reachConfirmation();

        await type(loader, value);

        expect(await (await deleteButton(loader)).isDisabled()).toBe(true);
        expect(remove).not.toHaveBeenCalled();
      },
    );

    it.each(['Ana@Example.test', 'ana@example.TEST', '  ANA@EXAMPLE.TEST  '])(
      'enables the button for %j and deletes with the grant',
      async (value) => {
        const { loader } = await reachConfirmation();

        await type(loader, value);
        await press(loader, 'Delete account');

        expect(remove).toHaveBeenCalledExactlyOnceWith('grant-1', value.trim());
      },
    );

    it('signs out with a full load to the sign-in page and its notice after the deletion', async () => {
      const { loader } = await reachConfirmation();

      await type(loader, 'ana@example.test');
      await press(loader, 'Delete account');

      expect(openInLanguage).toHaveBeenCalledExactlyOnceWith(
        'en',
        '/sign-in?notice=accountDeleted',
      );
    });

    it('returns to the blockers when the deletion found new ones', async () => {
      remove.mockResolvedValue({ kind: 'blocked' });
      const { loader, element } = await reachConfirmation();
      blockers.mockResolvedValue({ kind: 'loaded', blockers: [activeOrganization] });

      await type(loader, 'ana@example.test');
      await press(loader, 'Delete account');

      expect(title(element)).toBe("You can't delete your account yet");
      expect(element.querySelector('li')?.textContent).toContain('Acme');
      expect(openInLanguage).not.toHaveBeenCalled();
    });

    it('starts over when the grant expired', async () => {
      remove.mockResolvedValue({ kind: 'expired' });
      const { loader, element } = await reachConfirmation();

      await type(loader, 'ana@example.test');
      await press(loader, 'Delete account');

      expect(title(element)).toBe('Delete account');
      expect(alert(element)).toBe('Your confirmation has expired. Start again.');
      expect(reset).toHaveBeenCalled();
    });

    it('explains an e-mail the server did not accept', async () => {
      remove.mockResolvedValue({ kind: 'emailMismatch' });
      const { loader, element } = await reachConfirmation();

      await type(loader, 'ana@example.test');
      await press(loader, 'Delete account');

      expect(alert(element)).toBe("That e-mail address doesn't match your account.");
      expect(openInLanguage).not.toHaveBeenCalled();
    });

    it('shows the rate limit notice', async () => {
      remove.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 90 });
      const { loader, element } = await reachConfirmation();

      await type(loader, 'ana@example.test');
      await press(loader, 'Delete account');

      expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain('1:30');
    });

    it('shows another failure as an alert', async () => {
      remove.mockResolvedValue({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
      const { loader, element } = await reachConfirmation();

      await type(loader, 'ana@example.test');
      await press(loader, 'Delete account');

      expect(alert(element)).toBe('The service is unavailable right now. Try again soon.');
    });

    it('uses the danger color on the delete button only', async () => {
      const { element } = await reachConfirmation();

      const buttons = Array.from(element.querySelectorAll('button'));
      const danger = buttons.filter((button) => button.className.includes('--mat-sys-error'));

      expect(danger).toHaveLength(1);
      expect(danger[0].textContent.trim()).toBe('Delete account');
    });
  });
});
