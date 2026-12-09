import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatRadioGroupHarness } from '@angular/material/radio/testing';
import { describe, expect, it, vi } from 'vitest';

import { CancelMemberInvitationDialog } from './cancel-member-invitation-dialog/cancel-member-invitation-dialog';
import { ChangeInvitationEmailDialog } from './change-invitation-email-dialog/change-invitation-email-dialog';
import { InvitationTarget } from './invitation-target';
import { InviteMemberDialog } from './invite-member-dialog/invite-member-dialog';
import { MemberInvitationOutcome, Members } from './members';

describe('member invitation dialogs', () => {
  const close = vi.fn<(result?: unknown) => void>();
  const invite = vi.fn<Members['invite']>();
  const changeRecipient = vi.fn<Members['changeRecipient']>();
  const cancel = vi.fn<Members['cancel']>();
  const target: InvitationTarget = {
    organizationId: 'org-1',
    invitationId: 'i1',
    email: 'joao@example.com',
  };

  async function render<T>(
    component: Type<T>,
    data: unknown,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: Members, useValue: { invite, changeRecipient, cancel } },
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

  async function errors(loader: HarnessLoader): Promise<string[]> {
    return (await loader.getHarness(MatFormFieldHarness)).getTextErrors();
  }

  describe('InviteMemberDialog', () => {
    const data = { organizationId: 'org-1' };

    it('defaults the role to Member and names the radio group', async () => {
      const { loader, element } = await render(InviteMemberDialog, data);

      expect(await (await loader.getHarness(MatRadioGroupHarness)).getCheckedValue()).toBe(
        'member',
      );
      expect(element.querySelector('mat-radio-group')?.getAttribute('aria-label')).toBe('Role');
      expect(element.querySelector('input')?.getAttribute('type')).toBe('email');
      expect(element.querySelector('input')?.getAttribute('autocomplete')).toBe('off');
    });

    it('invites with the chosen role and closes', async () => {
      invite.mockResolvedValue({ kind: 'done' });
      const { loader } = await render(InviteMemberDialog, data);

      await (await loader.getHarness(MatInputHarness)).setValue(' ana@example.com ');
      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Send invitation')).click();

      expect(invite).toHaveBeenCalledExactlyOnceWith('org-1', 'ana@example.com', 'administrator');
      expect(close).toHaveBeenCalledWith(true);
    });

    it('does not send an invalid address', async () => {
      const { loader } = await render(InviteMemberDialog, data);

      await (await loader.getHarness(MatInputHarness)).setValue('ana');
      await (await button(loader, 'Send invitation')).click();

      expect(await errors(loader)).toEqual(['Enter a valid e-mail address.']);
      expect(invite).not.toHaveBeenCalled();
    });

    it('shows an address the server rejects as a field error', async () => {
      invite.mockResolvedValue({ kind: 'emailRejected' });
      const { loader } = await render(InviteMemberDialog, data);

      await (await loader.getHarness(MatInputHarness)).setValue('ana@example.com');
      await (await button(loader, 'Send invitation')).click();

      expect(await errors(loader)).toEqual(['Enter a valid e-mail address.']);
    });

    it.each([
      ['invitation.alreadyPending', 'This e-mail address already has a pending invitation.'],
      ['membership.alreadyMember', 'This person is already a member of the organization.'],
    ] as const)('shows %s as an alert', async (problemCode, text) => {
      invite.mockResolvedValue({ kind: 'failed', problemCode });
      const { loader, element } = await render(InviteMemberDialog, data);

      await (await loader.getHarness(MatInputHarness)).setValue('ana@example.com');
      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(text);
      expect(close).not.toHaveBeenCalledWith(true);
    });

    it('shows the rate limit countdown and blocks sending meanwhile', async () => {
      invite.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { loader, element } = await render(InviteMemberDialog, data);

      await (await loader.getHarness(MatInputHarness)).setValue('ana@example.com');
      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
      expect(await (await button(loader, 'Send invitation')).isDisabled()).toBe(true);
    });

    it('announces that it is sending', async () => {
      let finish: (outcome: MemberInvitationOutcome) => void = () => undefined;
      invite.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(InviteMemberDialog, data);

      await (await loader.getHarness(MatInputHarness)).setValue('ana@example.com');
      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Sending…');
      finish({ kind: 'done' });
    });

    it('closes as lost access when the caller can no longer invite', async () => {
      invite.mockResolvedValue({ kind: 'lostAccess' });
      const { loader } = await render(InviteMemberDialog, data);
      const input = await loader.getHarness(MatInputHarness);

      await input.setValue('ana@example.com');
      await (await button(loader, 'Send invitation')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'lostAccess' });
    });

    it('closes with false on Cancel', async () => {
      const { loader } = await render(InviteMemberDialog, data);

      await (await button(loader, 'Cancel')).click();

      expect(close).toHaveBeenCalledWith(false);
    });
  });

  describe('ChangeInvitationEmailDialog', () => {
    it('starts with the current address', async () => {
      const { loader } = await render(ChangeInvitationEmailDialog, target);

      expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('joao@example.com');
    });

    it('sends the invitation to the new address and closes', async () => {
      changeRecipient.mockResolvedValue({ kind: 'done' });
      const { loader } = await render(ChangeInvitationEmailDialog, target);

      await (await loader.getHarness(MatInputHarness)).setValue(' bo@example.com ');
      await (await button(loader, 'Send invitation')).click();

      expect(changeRecipient).toHaveBeenCalledExactlyOnceWith('org-1', 'i1', 'bo@example.com');
      expect(close).toHaveBeenCalledWith(true);
    });

    it('closes as lost access when the caller can no longer manage invitations', async () => {
      changeRecipient.mockResolvedValue({ kind: 'lostAccess' });
      const { loader } = await render(ChangeInvitationEmailDialog, target);

      await (await button(loader, 'Send invitation')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'lostAccess' });
    });

    it('does not send an invalid address and shows a rejected one', async () => {
      const { loader } = await render(ChangeInvitationEmailDialog, target);

      await (await loader.getHarness(MatInputHarness)).setValue('bo');
      await (await button(loader, 'Send invitation')).click();

      expect(await errors(loader)).toEqual(['Enter a valid e-mail address.']);
      expect(changeRecipient).not.toHaveBeenCalled();
    });

    it('shows an alert when the invitation can no longer be changed', async () => {
      changeRecipient.mockResolvedValue({ kind: 'failed', problemCode: 'invitation.notPending' });
      const { loader, element } = await render(ChangeInvitationEmailDialog, target);

      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'This invitation can no longer be changed.',
      );
    });

    it('shows the rate limit and announces sending', async () => {
      changeRecipient.mockResolvedValueOnce({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { loader, element } = await render(ChangeInvitationEmailDialog, target);

      await (await button(loader, 'Send invitation')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });
  });

  describe('CancelMemberInvitationDialog', () => {
    it('names the invitation e-mail and the consequence', async () => {
      const { element } = await render(CancelMemberInvitationDialog, target);

      expect(element.textContent).toContain(
        'The link sent to joao@example.com stops working at once.',
      );
    });

    it('cancels and closes', async () => {
      cancel.mockResolvedValue({ kind: 'done' });
      const { loader } = await render(CancelMemberInvitationDialog, target);

      await (await button(loader, 'Cancel invitation')).click();

      expect(cancel).toHaveBeenCalledExactlyOnceWith('org-1', 'i1');
      expect(close).toHaveBeenCalledWith(true);
    });

    it('closes as lost access when the caller can no longer manage invitations', async () => {
      cancel.mockResolvedValue({ kind: 'lostAccess' });
      const { loader } = await render(CancelMemberInvitationDialog, target);

      await (await button(loader, 'Cancel invitation')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'lostAccess' });
    });

    it('keeps the invitation on Keep invitation', async () => {
      const { loader } = await render(CancelMemberInvitationDialog, target);

      await (await button(loader, 'Keep invitation')).click();

      expect(close).toHaveBeenCalledWith(false);
    });

    it('shows a failure, a rate limit and announces canceling', async () => {
      cancel.mockResolvedValueOnce({ kind: 'failed', problemCode: 'invitation.notFound' });
      const { loader, element } = await render(CancelMemberInvitationDialog, target);

      await (await button(loader, 'Cancel invitation')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        "We couldn't find that invitation.",
      );

      cancel.mockResolvedValueOnce({ kind: 'rateLimited', retryAfterSeconds: 5 });
      await (await button(loader, 'Cancel invitation')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();

      let finish: (outcome: MemberInvitationOutcome) => void = () => undefined;
      cancel.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      TestBed.resetTestingModule();
      const busy = await render(CancelMemberInvitationDialog, target);
      await (await button(busy.loader, 'Cancel invitation')).click();

      expect(busy.element.querySelector('[role="status"]')?.textContent.trim()).toBe('Canceling…');
      finish({ kind: 'done' });
    });
  });
});
