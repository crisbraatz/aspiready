import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatRadioGroupHarness } from '@angular/material/radio/testing';
import { describe, expect, it, vi } from 'vitest';

import { MemberDetailResponse } from '../../../api/generated/model';
import { BlockMemberDialog } from './block-member-dialog/block-member-dialog';
import { ChangeRoleDialog } from './change-role-dialog/change-role-dialog';
import { MemberDialogData } from './membership-dialog';
import { MemberChangeOutcome, MemberRemovalOutcome, Members } from './members';
import { RemoveMemberDialog } from './remove-member-dialog/remove-member-dialog';

describe('membership dialogs', () => {
  const close = vi.fn<(result?: unknown) => void>();
  const changeRole = vi.fn<Members['changeRole']>();
  const block = vi.fn<Members['block']>();
  const unblock = vi.fn<Members['unblock']>();
  const remove = vi.fn<Members['remove']>();
  const detail: MemberDetailResponse = {
    accountId: 'm1',
    name: 'Carla Dias',
    email: 'carla@example.com',
    role: 'member',
    status: 'active',
    joinedAt: '2026-12-08T10:00:00Z',
    isSelf: false,
    version: '7',
    viewerRole: 'administrator',
    photoVersion: null,
  };

  async function render<T>(
    component: Type<T>,
    member: MemberDetailResponse = detail,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    const data: MemberDialogData = { organizationId: 'org-1', member };
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: Members, useValue: { changeRole, block, unblock, remove } },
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

  const changed: MemberChangeOutcome = {
    kind: 'changed',
    member: { ...detail, role: 'administrator' },
  };

  describe('ChangeRoleDialog', () => {
    it('preselects the current role and keeps Save disabled until it changes', async () => {
      const { loader } = await render(ChangeRoleDialog);
      const group = await loader.getHarness(MatRadioGroupHarness);
      const save = await button(loader, 'Save role');

      expect(await group.getCheckedValue()).toBe('member');
      expect(await save.isDisabled()).toBe(true);

      await group.checkRadioButton({ label: /Administrator/u });

      expect(await save.isDisabled()).toBe(false);
    });

    it('says why Save is disabled until the role changes', async () => {
      const { loader, element } = await render(ChangeRoleDialog);
      const save = await button(loader, 'Save role');
      const hint = element.querySelector('#change-role-unchanged');

      expect(hint?.textContent.trim()).toBe('Choose a different role to save.');
      expect(await (await save.host()).getAttribute('aria-describedby')).toBe(
        'change-role-unchanged',
      );

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });

      expect(element.querySelector('#change-role-unchanged')).toBeNull();
      expect(await (await save.host()).getAttribute('aria-describedby')).toBeNull();
    });

    it('closes as lost access when the caller can no longer manage members', async () => {
      changeRole.mockResolvedValue({ kind: 'lostAccess' });
      const { loader } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'lostAccess' });
    });

    it('names the radio group and describes each role', async () => {
      const { element } = await render(ChangeRoleDialog);

      expect(element.querySelector('mat-radio-group')?.getAttribute('aria-label')).toBe('Role');
      expect(element.textContent).toContain(
        'Can also invite, change roles, block and remove members.',
      );
    });

    it('sends the loaded version and closes with the updated member', async () => {
      changeRole.mockResolvedValue(changed);
      const { loader } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(changeRole).toHaveBeenCalledExactlyOnceWith('org-1', 'm1', 'administrator', '7');
      expect(close).toHaveBeenCalledWith({ kind: 'changed', member: changed.member });
    });

    it('closes as stale when the member changed meanwhile', async () => {
      changeRole.mockResolvedValue({ kind: 'versionMismatch' });
      const { loader } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'stale' });
    });

    it.each([
      [
        'membership.lastAdministrator',
        'The organization needs at least one active administrator. Make someone else an administrator first.',
      ],
      ['membership.self', "You can't change your own membership. Ask another administrator."],
    ] as const)('shows %s as an alert and stays open', async (problemCode, text) => {
      changeRole.mockResolvedValue({ kind: 'failed', problemCode });
      const { loader, element } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(text);
    });

    it('shows the rate limit countdown', async () => {
      changeRole.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { loader, element } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });

    it('shows the limiter message when the service is unavailable', async () => {
      changeRole.mockResolvedValue({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
      const { loader, element } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'The service is unavailable right now. Try again soon.',
      );
    });

    it('announces that it is saving and marks the button busy', async () => {
      let finish: (outcome: MemberChangeOutcome) => void = () => undefined;
      changeRole.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(ChangeRoleDialog);

      await (
        await loader.getHarness(MatRadioGroupHarness)
      ).checkRadioButton({ label: /Administrator/u });
      await (await button(loader, 'Save role')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Saving…');
      expect(element.querySelector('button[aria-busy="true"]')).not.toBeNull();
      finish(changed);
    });

    it('closes without a result on Cancel', async () => {
      const { loader } = await render(ChangeRoleDialog);

      await (await button(loader, 'Cancel')).click();

      expect(close).toHaveBeenCalledWith();
    });
  });

  describe('BlockMemberDialog', () => {
    it('states the consequence of blocking in one sentence', async () => {
      const { element } = await render(BlockMemberDialog);

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Block this member?');
      expect(element.textContent).toContain(
        'Carla Dias loses access to the organization on their next request',
      );
    });

    it('blocks with the loaded version and closes with the updated member', async () => {
      block.mockResolvedValue(changed);
      const { loader } = await render(BlockMemberDialog);

      await (await button(loader, 'Block member')).click();

      expect(block).toHaveBeenCalledExactlyOnceWith('org-1', 'm1', '7');
      expect(close).toHaveBeenCalledWith({ kind: 'changed', member: changed.member });
    });

    it('unblocks a blocked member', async () => {
      unblock.mockResolvedValue(changed);
      const { loader, element } = await render(BlockMemberDialog, { ...detail, status: 'blocked' });

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Unblock this member?');
      await (await button(loader, 'Unblock member')).click();

      expect(unblock).toHaveBeenCalledExactlyOnceWith('org-1', 'm1', '7');
      expect(block).not.toHaveBeenCalled();
    });

    it('closes as lost access when the caller can no longer manage members', async () => {
      block.mockResolvedValue({ kind: 'lostAccess' });
      const { loader } = await render(BlockMemberDialog);

      await (await button(loader, 'Block member')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'lostAccess' });
    });

    it('closes as stale on a version mismatch', async () => {
      block.mockResolvedValue({ kind: 'versionMismatch' });
      const { loader } = await render(BlockMemberDialog);

      await (await button(loader, 'Block member')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'stale' });
    });

    it('shows the last administrator refusal and the rate limit', async () => {
      block.mockResolvedValueOnce({ kind: 'failed', problemCode: 'membership.lastAdministrator' });
      const { loader, element } = await render(BlockMemberDialog);

      await (await button(loader, 'Block member')).click();

      expect(element.querySelector('[role="alert"]')?.textContent).toContain(
        'at least one active administrator',
      );

      block.mockResolvedValueOnce({ kind: 'rateLimited', retryAfterSeconds: 10 });
      await (await button(loader, 'Block member')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });

    it('announces that it is blocking', async () => {
      let finish: (outcome: MemberChangeOutcome) => void = () => undefined;
      block.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(BlockMemberDialog);

      await (await button(loader, 'Block member')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Blocking…');
      finish(changed);
    });
  });

  describe('RemoveMemberDialog', () => {
    it('says that the account and history are kept and a new invitation is needed', async () => {
      const { element } = await render(RemoveMemberDialog);

      expect(element.textContent).toContain('Their account and history are kept.');
      expect(element.textContent).toContain('They need a new invitation to come back.');
    });

    it('removes with the loaded version and closes as removed', async () => {
      remove.mockResolvedValue({ kind: 'removed' });
      const { loader } = await render(RemoveMemberDialog);

      await (await button(loader, 'Remove member')).click();

      expect(remove).toHaveBeenCalledExactlyOnceWith('org-1', 'm1', '7');
      expect(close).toHaveBeenCalledWith({ kind: 'removed' });
    });

    it('closes as lost access when the caller can no longer manage members', async () => {
      remove.mockResolvedValue({ kind: 'lostAccess' });
      const { loader } = await render(RemoveMemberDialog);

      await (await button(loader, 'Remove member')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'lostAccess' });
    });

    it('closes as stale on a version mismatch', async () => {
      remove.mockResolvedValue({ kind: 'versionMismatch' });
      const { loader } = await render(RemoveMemberDialog);

      await (await button(loader, 'Remove member')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'stale' });
    });

    it('shows a failure and a rate limit', async () => {
      remove.mockResolvedValueOnce({ kind: 'failed', problemCode: 'membership.notFound' });
      const { loader, element } = await render(RemoveMemberDialog);

      await (await button(loader, 'Remove member')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        "We couldn't find that member.",
      );

      remove.mockResolvedValueOnce({ kind: 'rateLimited', retryAfterSeconds: null });
      await (await button(loader, 'Remove member')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });

    it('announces that it is removing', async () => {
      let finish: (outcome: MemberRemovalOutcome) => void = () => undefined;
      remove.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(RemoveMemberDialog);

      await (await button(loader, 'Remove member')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Removing…');
      finish({ kind: 'removed' });
    });

    it('keeps the member on Keep member', async () => {
      const { loader } = await render(RemoveMemberDialog);

      await (await button(loader, 'Keep member')).click();

      expect(close).toHaveBeenCalledWith();
    });
  });
});
