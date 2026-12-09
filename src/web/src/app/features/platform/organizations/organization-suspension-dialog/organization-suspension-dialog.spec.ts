import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { describe, expect, it, vi } from 'vitest';

import { PlatformOrganizationDetailResponse } from '../../../../api/generated/model';
import { OrganizationSuspensionDialogData } from '../organization-dialog';
import { PlatformOrganizations, SuspensionOutcome } from '../platform-organizations';
import { OrganizationSuspensionDialog } from './organization-suspension-dialog';

describe('OrganizationSuspensionDialog', () => {
  const close = vi.fn<(result?: unknown) => void>();
  const suspend = vi.fn<PlatformOrganizations['suspend']>();
  const reactivate = vi.fn<PlatformOrganizations['reactivate']>();
  const organization: PlatformOrganizationDetailResponse = {
    organizationId: 'o1',
    name: 'Acme Ltd',
    status: 'active',
    responsibleEmail: null,
    invitationManageable: false,
    databaseName: 'org_1',
    logoVersion: null,
    createdAt: '2026-12-01T10:00:00Z',
    version: '3',
  };
  const changed: SuspensionOutcome = {
    kind: 'changed',
    organization: { ...organization, status: 'suspended', version: '4' },
  };

  async function render(
    target: PlatformOrganizationDetailResponse = organization,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    const data: OrganizationSuspensionDialogData = { organization: target };
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: PlatformOrganizations, useValue: { suspend, reactivate } },
      ],
    });
    const fixture = TestBed.createComponent(OrganizationSuspensionDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  function button(loader: HarnessLoader, text: string): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text }));
  }

  describe('suspend', () => {
    it('names the organization and states what suspending does', async () => {
      const { element } = await render();

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Suspend Acme Ltd?');
      expect(element.textContent).toContain('lose access from their next request');
      expect(element.textContent).toContain('Nothing is deleted');
    });

    it('names an organization without a name', async () => {
      const { element } = await render({ ...organization, name: null });

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Suspend this organization?');
    });

    it('uses the error color on the confirmation', async () => {
      const { element } = await render();
      const confirm = Array.from(element.querySelectorAll('button')).find(
        (candidate) => candidate.textContent.trim() === 'Suspend organization',
      );

      expect(confirm?.className).toContain('--mat-sys-error');
    });

    it('suspends with the loaded version and closes with the updated organization', async () => {
      suspend.mockResolvedValue(changed);
      const { loader } = await render();

      await (await button(loader, 'Suspend organization')).click();

      expect(suspend).toHaveBeenCalledExactlyOnceWith('o1', '3');
      expect(reactivate).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledWith(changed);
    });

    it('closes as stale when the organization changed meanwhile', async () => {
      suspend.mockResolvedValue({ kind: 'versionMismatch' });
      const { loader } = await render();

      await (await button(loader, 'Suspend organization')).click();

      expect(close).toHaveBeenCalledWith({ kind: 'stale' });
    });

    it.each(['forbidden', 'notFound'] as const)('closes as %s', async (kind) => {
      suspend.mockResolvedValue({ kind });
      const { loader } = await render();

      await (await button(loader, 'Suspend organization')).click();

      expect(close).toHaveBeenCalledWith({ kind });
    });

    it('shows a conflict message as an alert and stays open', async () => {
      suspend.mockResolvedValue({ kind: 'failed', problemCode: 'organization.notActive' });
      const { loader, element } = await render();

      await (await button(loader, 'Suspend organization')).click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).not.toBe('');
      expect(close).not.toHaveBeenCalled();
    });

    it('shows the rate limit countdown and disables the confirmation', async () => {
      suspend.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { loader, element } = await render();

      await (await button(loader, 'Suspend organization')).click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
      expect(await (await button(loader, 'Suspend organization')).isDisabled()).toBe(true);
    });

    it('announces that it is suspending and marks the button busy', async () => {
      let finish: (outcome: SuspensionOutcome) => void = () => undefined;
      suspend.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render();

      await (await button(loader, 'Suspend organization')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Suspending…');
      expect(element.querySelector('button[aria-busy="true"]')).not.toBeNull();
      finish(changed);
    });

    it('closes without a result on Cancel', async () => {
      const { loader } = await render();

      await (await button(loader, 'Cancel')).click();

      expect(close).toHaveBeenCalledWith();
    });
  });

  describe('reactivate', () => {
    const suspended: PlatformOrganizationDetailResponse = { ...organization, status: 'suspended' };

    it('says the members get access again', async () => {
      const { element } = await render(suspended);

      expect(element.querySelector('h2')?.textContent.trim()).toBe('Reactivate Acme Ltd?');
      expect(element.textContent).toContain('get access again');
    });

    it('does not use the error color on the confirmation', async () => {
      const { element } = await render(suspended);
      const confirm = Array.from(element.querySelectorAll('button')).find(
        (candidate) => candidate.textContent.trim() === 'Reactivate organization',
      );

      expect(confirm?.className).not.toContain('--mat-sys-error');
    });

    it('reactivates with the loaded version and closes with the updated organization', async () => {
      reactivate.mockResolvedValue(changed);
      const { loader } = await render(suspended);

      await (await button(loader, 'Reactivate organization')).click();

      expect(reactivate).toHaveBeenCalledExactlyOnceWith('o1', '3');
      expect(suspend).not.toHaveBeenCalled();
      expect(close).toHaveBeenCalledWith(changed);
    });

    it('announces that it is reactivating', async () => {
      let finish: (outcome: SuspensionOutcome) => void = () => undefined;
      reactivate.mockReturnValue(new Promise((resolve) => (finish = resolve)));
      const { loader, element } = await render(suspended);

      await (await button(loader, 'Reactivate organization')).click();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Reactivating…');
      finish(changed);
    });
  });
});
