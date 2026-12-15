import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { describe, expect, it, vi } from 'vitest';

import { PlatformAccountDetailResponse } from '../../../api/generated/model';
import { AccountDialogData } from './account-dialog';
import { BlockAccountDialog } from './block-account-dialog/block-account-dialog';
import { AccountChangeOutcome, PlatformAccounts } from './platform-accounts';

describe('account access dialogs', () => {
  const close = vi.fn<(result?: unknown) => void>();
  const block = vi.fn<PlatformAccounts['block']>();
  const unblock = vi.fn<PlatformAccounts['unblock']>();
  const account: PlatformAccountDetailResponse = {
    accountId: 'a1',
    name: 'Carla Dias',
    email: 'carla@example.test',
    status: 'active',
    createdAt: '2026-12-03T10:00:00Z',
    lastAccessAt: null,
    isPlatformAdministrator: false,
    activeSessionCount: '2',
    isSelf: false,
    version: '7',
    photoVersion: null,
  };
  const changed: AccountChangeOutcome = {
    kind: 'changed',
    account: { ...account, status: 'blocked', version: '8' },
  };

  async function render(
    target: PlatformAccountDetailResponse = account,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    const data: AccountDialogData = { account: target };
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: PlatformAccounts, useValue: { block, unblock } },
      ],
    });
    const fixture = TestBed.createComponent(BlockAccountDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  function button(loader: HarnessLoader, text: string): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text }));
  }

  describe('block', () => {
    it('names the person and states what blocking does', async () => {
      const { element } = await render();

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Block Carla Dias?');
      expect(element.textContent).toContain('Every session of this person ends at once');
      expect(element.textContent).toContain('neither sign in nor recover the account');
      expect(element.textContent).toContain('memberships stay as they are');
    });

    it('blocks with the loaded version and closes with the updated account', async () => {
      block.mockResolvedValue(changed);
      const { loader } = await render();

      await (await button(loader, 'Block account')).click();

      expect(block).toHaveBeenCalledExactlyOnceWith('a1', '7');
      expect(unblock).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledWith(changed);
    });

    it('closes as stale when the account changed meanwhile', async () => {
      block.mockResolvedValue({ kind: 'versionMismatch' });
      const { loader } = await render();

      await (await button(loader, 'Block account')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'stale' });
    });

    it.each(['forbidden', 'notFound'] as const)('closes as %s', async (kind) => {
      block.mockResolvedValue({ kind });
      const { loader } = await render();

      await (await button(loader, 'Block account')).click();

      expect(close).toHaveBeenCalledWith({ kind });
    });

    it('shows the last administrator refusal as an alert and stays open', async () => {
      block.mockResolvedValue({
        kind: 'failed',
        problemCode: 'account.lastPlatformAdministrator',
      });
      const { loader, element } = await render();

      await (await button(loader, 'Block account')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'The platform needs at least one active platform administrator. Make someone else a platform administrator first.',
      );
      expect(close).not.toHaveBeenCalled();
    });

    it('shows the rate limit countdown and disables the confirmation', async () => {
      block.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { loader, element } = await render();

      await (await button(loader, 'Block account')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
      expect(await (await button(loader, 'Block account')).isDisabled()).toBe(true);
    });

    it('announces that it is blocking and marks the button busy', async () => {
      let finish: (outcome: AccountChangeOutcome) => void = () => undefined;
      block.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render();

      await (await button(loader, 'Block account')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Blocking…');
      expect(element.querySelector('button[aria-busy="true"]')).not.toBeNull();
      finish(changed);
    });

    it('closes without a result on Cancel', async () => {
      const { loader } = await render();

      await (await button(loader, 'Cancel')).click();

      expect(close).toHaveBeenCalledWith();
    });
  });

  describe('unblock', () => {
    const blocked: PlatformAccountDetailResponse = { ...account, status: 'blocked' };

    it('says the person can sign in again and that no old session comes back', async () => {
      const { element } = await render(blocked);

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Unblock Carla Dias?');
      expect(element.textContent).toContain('can sign in again');
      expect(element.textContent).toContain('No earlier session comes back');
    });

    it('unblocks with the loaded version and closes with the updated account', async () => {
      unblock.mockResolvedValue(changed);
      const { loader } = await render(blocked);

      await (await button(loader, 'Unblock account')).click();

      expect(unblock).toHaveBeenCalledExactlyOnceWith('a1', '7');
      expect(block).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledWith(changed);
    });

    it('announces that it is unblocking', async () => {
      let finish: (outcome: AccountChangeOutcome) => void = () => undefined;
      unblock.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(blocked);

      await (await button(loader, 'Unblock account')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Unblocking…');
      finish(changed);
    });
  });
});
