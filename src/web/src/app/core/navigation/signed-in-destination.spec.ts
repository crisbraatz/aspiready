import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { MyOrganizationResponse } from '../../api/generated/model';
import { CurrentAccount } from '../session/current-account';
import { MyOrganizations } from '../session/my-organizations';
import { LastOrganization } from './last-organization';
import { SignedInDestination } from './signed-in-destination';

function organization(
  organizationId: string,
  overrides: Partial<MyOrganizationResponse> = {},
): MyOrganizationResponse {
  return {
    organizationId,
    name: organizationId,
    status: 'active',
    logoVersion: null,
    needsConfiguration: false,
    ready: true,
    role: 'member',
    ...overrides,
  };
}

describe('SignedInDestination', () => {
  const clearAccount = vi.fn();
  const clearOrganizations = vi.fn();
  const loadAccount = vi.fn(() => Promise.resolve());
  const reload = vi.fn<() => Promise<readonly MyOrganizationResponse[] | null>>();
  const load = vi.fn<() => Promise<readonly MyOrganizationResponse[] | null>>();
  let lastUsed: string | null;
  let platformAdministrator: boolean;

  function destination(): SignedInDestination {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: MyOrganizations, useValue: { reload, load, clear: clearOrganizations } },
        {
          provide: CurrentAccount,
          useValue: {
            clear: clearAccount,
            load: loadAccount,
            isPlatformAdministrator: () => platformAdministrator,
          },
        },
        { provide: LastOrganization, useValue: { read: () => lastUsed } },
      ],
    });

    return TestBed.inject(SignedInDestination);
  }

  beforeEach(() => {
    vi.clearAllMocks();
    lastUsed = null;
    platformAdministrator = false;
  });

  describe('resolve', () => {
    it('returns the return URL and still forgets the previous account', async () => {
      const result = await destination().resolve('/account/security?tab=1');

      expect(result).toBe('/account/security?tab=1');
      expect(clearAccount).toHaveBeenCalledOnce();
      expect(clearOrganizations).toHaveBeenCalledOnce();
      expect(reload).not.toHaveBeenCalled();
    });

    it('sends an administrator with an organization to configure to its configuration', async () => {
      reload.mockResolvedValue([
        organization('a'),
        organization('b', {
          role: 'administrator',
          needsConfiguration: true,
          status: 'needsConfiguration',
        }),
      ]);
      lastUsed = 'a';

      expect(await destination().resolve()).toBe('/organizations/b/configure');
    });

    it.each([
      ['a member', { role: 'member', ready: true }],
      ['an organization that is not ready', { role: 'administrator', ready: false }],
    ])('does not force configuration for %s', async (_name, overrides) => {
      reload.mockResolvedValue([
        organization('a'),
        organization('b', { ...overrides, needsConfiguration: true, status: 'needsConfiguration' }),
      ]);

      expect(await destination().resolve()).toBe('/organizations/a');
    });

    it('opens the last used organization when it is still listed and active', async () => {
      reload.mockResolvedValue([organization('a'), organization('b')]);
      lastUsed = 'b';

      expect(await destination().resolve()).toBe('/organizations/b');
    });

    it.each([
      ['no longer listed', 'gone'],
      ['malformed', null],
    ])('ignores a last used organization that is %s', async (_name, stored) => {
      reload.mockResolvedValue([organization('a'), organization('b')]);
      lastUsed = stored;

      expect(await destination().resolve()).toBe('/organizations');
    });

    it('ignores a suspended last used organization', async () => {
      reload.mockResolvedValue([organization('a'), organization('b', { status: 'suspended' })]);
      lastUsed = 'b';

      expect(await destination().resolve()).toBe('/organizations/a');
    });

    it('opens the only active organization', async () => {
      reload.mockResolvedValue([organization('a'), organization('b', { status: 'suspended' })]);

      expect(await destination().resolve()).toBe('/organizations/a');
    });

    it('opens the list when several organizations are active', async () => {
      reload.mockResolvedValue([organization('a'), organization('b')]);

      expect(await destination().resolve()).toBe('/organizations');
    });

    it('opens the no-organization page for people without organizations', async () => {
      reload.mockResolvedValue([]);

      expect(await destination().resolve()).toBe('/organizations');
    });

    it('sends platform administrators without organizations to platform administration', async () => {
      reload.mockResolvedValue([]);
      platformAdministrator = true;

      expect(await destination().resolve()).toBe('/platform/organizations');
    });

    it('opens the list when the organizations cannot be read', async () => {
      reload.mockResolvedValue(null);
      platformAdministrator = true;

      expect(await destination().resolve()).toBe('/organizations');
    });
  });

  describe('appHome', () => {
    it('opens the overview of the last used organization', async () => {
      load.mockResolvedValue([organization('a'), organization('b')]);
      lastUsed = 'b';

      expect(await destination().appHome()).toBe('/organizations/b');
    });

    it.each([
      ['not stored', null],
      ['not listed', 'gone'],
    ])('opens the list when the last used organization is %s', async (_name, stored) => {
      load.mockResolvedValue([organization('a')]);
      lastUsed = stored;

      expect(await destination().appHome()).toBe('/organizations');
    });

    it('opens the list when the organizations cannot be read', async () => {
      load.mockResolvedValue(null);
      lastUsed = 'a';

      expect(await destination().appHome()).toBe('/organizations');
    });
  });
});
