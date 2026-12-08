import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { describe, expect, it, vi } from 'vitest';

import { CancelInvitationDialog } from './cancel-invitation-dialog/cancel-invitation-dialog';
import { ChangeResponsibleDialog } from './change-responsible-dialog/change-responsible-dialog';
import { InvitationTarget } from './invitation-target';
import { InvitationOutcome, PlatformOrganizations } from './platform-organizations';

describe('invitation management dialogs', () => {
  const close = vi.fn<(result: boolean) => void>();
  const changeRecipient = vi.fn<(id: string, email: string) => Promise<InvitationOutcome>>();
  const revoke = vi.fn<(id: string) => Promise<InvitationOutcome>>();
  const target: InvitationTarget = {
    organizationId: 'org-1',
    label: 'Acme Ltd',
    email: 'ana@example.com',
  };

  async function render<T>(
    component: Type<T>,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: target },
        { provide: PlatformOrganizations, useValue: { changeRecipient, revoke } },
      ],
    });
    const fixture = TestBed.createComponent(component);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  function button(loader: HarnessLoader, text: string): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text }));
  }

  describe('ChangeResponsibleDialog', () => {
    it('starts with the current address', async () => {
      const { loader, element } = await render(ChangeResponsibleDialog);

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Change responsible e-mail');
      expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('ana@example.com');
    });

    it('sends the invitation to the new address and closes', async () => {
      changeRecipient.mockResolvedValue({ kind: 'done' });
      const { loader } = await render(ChangeResponsibleDialog);

      const input = await loader.getHarness(MatInputHarness);
      await input.setValue(' bo@example.com ');
      await (await button(loader, 'Send invitation')).click();

      expect(changeRecipient).toHaveBeenCalledExactlyOnceWith('org-1', 'bo@example.com');
      expect(close).toHaveBeenCalledWith(true);
    });

    it('does not send an invalid address', async () => {
      const { loader } = await render(ChangeResponsibleDialog);

      await (await loader.getHarness(MatInputHarness)).setValue('bo');
      await (await button(loader, 'Send invitation')).click();

      const field = await loader.getHarness(MatFormFieldHarness);
      expect(await field.getTextErrors()).toEqual(['Enter a valid e-mail address.']);
      expect(changeRecipient).not.toHaveBeenCalled();
    });

    it('shows an address the server rejects', async () => {
      changeRecipient.mockResolvedValue({ kind: 'emailRejected' });
      const { loader } = await render(ChangeResponsibleDialog);

      await (await button(loader, 'Send invitation')).click();

      const field = await loader.getHarness(MatFormFieldHarness);
      expect(await field.getTextErrors()).toEqual(['Enter a valid e-mail address.']);
    });

    it('says that the invitation changed meanwhile and stays open to try again', async () => {
      changeRecipient.mockResolvedValue({ kind: 'failed', problemCode: 'invitation.changed' });
      const { loader, element } = await render(ChangeResponsibleDialog);

      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'The invitation changed while we worked. Try again.',
      );
    });

    it('announces that it is sending while the request runs', async () => {
      let finish: (outcome: InvitationOutcome) => void = () => undefined;
      changeRecipient.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(ChangeResponsibleDialog);

      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Sending…');
      finish({ kind: 'done' });
    });

    it('shows a message when the invitation can no longer be changed', async () => {
      changeRecipient.mockResolvedValue({ kind: 'failed', problemCode: 'invitation.notPending' });
      const { loader, element } = await render(ChangeResponsibleDialog);

      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'This invitation can no longer be changed.',
      );
      expect(close).not.toHaveBeenCalledWith(true);
    });

    it('shows the rate limit notice', async () => {
      changeRecipient.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { loader, element } = await render(ChangeResponsibleDialog);

      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });

    it('closes without changes when cancelled', async () => {
      const { loader } = await render(ChangeResponsibleDialog);

      await (await button(loader, 'Cancel')).click();

      expect(close).toHaveBeenCalledWith(false);
    });
  });

  describe('CancelInvitationDialog', () => {
    it('names the organization and asks for confirmation', async () => {
      const { element } = await render(CancelInvitationDialog);

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Cancel this invitation?');
      expect(element.textContent).toContain('Acme Ltd');
    });

    it('revokes the invitation and closes', async () => {
      revoke.mockResolvedValue({ kind: 'done' });
      const { loader } = await render(CancelInvitationDialog);

      await (await button(loader, 'Cancel invitation')).click();

      expect(revoke).toHaveBeenCalledExactlyOnceWith('org-1');
      expect(close).toHaveBeenCalledWith(true);
    });

    it('announces that it is canceling while the request runs', async () => {
      let finish: (outcome: InvitationOutcome) => void = () => undefined;
      revoke.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(CancelInvitationDialog);

      await (await button(loader, 'Cancel invitation')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Canceling…');
      finish({ kind: 'done' });
    });

    it('keeps the invitation when the dialog is dismissed', async () => {
      const { loader } = await render(CancelInvitationDialog);

      await (await button(loader, 'Keep invitation')).click();

      expect(revoke).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledWith(false);
    });

    it('shows a failure and stays open', async () => {
      revoke.mockResolvedValue({ kind: 'failed', problemCode: 'invitation.notPending' });
      const { loader, element } = await render(CancelInvitationDialog);

      await (await button(loader, 'Cancel invitation')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'This invitation can no longer be changed.',
      );
    });

    it('shows the rate limit notice', async () => {
      revoke.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: null });
      const { loader, element } = await render(CancelInvitationDialog);

      await (await button(loader, 'Cancel invitation')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });
  });
});
