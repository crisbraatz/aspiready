import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';

import { CurrentAccount } from '../session/current-account';
import { MyOrganizations } from '../session/my-organizations';
import { LastOrganization } from './last-organization';
import { OrganizationContext } from './organization-context';

interface Listed {
  readonly organizationId: string;
  readonly role: string;
  readonly status: string;
}

const organizations = signal<readonly Listed[] | null>(null);
const platformAdministrator = signal(false);

function configure(): { router: Router; context: OrganizationContext } {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([
        {
          path: 'organizations/:organizationId',
          children: [{ path: 'members', children: [{ path: ':accountId', children: [] }] }],
        },
        { path: 'organizations', children: [] },
        { path: 'account', children: [] },
      ]),
      {
        provide: MyOrganizations,
        useValue: {
          items: organizations,
          find: (id: string | null) =>
            organizations()?.find((organization) => organization.organizationId === id) ?? null,
        },
      },
      { provide: CurrentAccount, useValue: { isPlatformAdministrator: platformAdministrator } },
    ],
  });

  return { router: TestBed.inject(Router), context: TestBed.inject(OrganizationContext) };
}

const lastUsedId = '0193c0de-0000-7000-8000-000000000001';

describe('OrganizationContext', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('has no organization outside organization routes', async () => {
    organizations.set([]);
    const { router, context } = configure();

    await router.navigateByUrl('/account');

    expect(context.organizationId()).toBeNull();
    expect(context.navigationContext().organization).toBeNull();
  });

  it('reads the organization id from the deepest route and joins the role', async () => {
    organizations.set([
      { organizationId: 'org-1', role: 'administrator', status: 'active' },
      { organizationId: 'org-2', role: 'member', status: 'active' },
    ]);
    platformAdministrator.set(true);
    const { router, context } = configure();

    await router.navigateByUrl('/organizations/org-2/members/account-7');

    expect(context.organizationId()).toBe('org-2');
    expect(context.navigationContext()).toEqual({
      organization: { organizationId: 'org-2', role: 'member' },
      isPlatformAdministrator: true,
    });
  });

  it('follows navigation between organizations', async () => {
    organizations.set([{ organizationId: 'org-1', role: 'member', status: 'active' }]);
    platformAdministrator.set(false);
    const { router, context } = configure();

    await router.navigateByUrl('/organizations/org-1');
    await router.navigateByUrl('/account');

    expect(context.organizationId()).toBeNull();
  });

  it('has no organization in the context when the id is not in the account list', async () => {
    organizations.set(null);
    const { router, context } = configure();

    await router.navigateByUrl('/organizations/org-9');

    expect(context.organizationId()).toBe('org-9');
    expect(context.navigationContext().organization).toBeNull();
  });

  describe('in the account area', () => {
    function remember(): void {
      TestBed.inject(LastOrganization).remember(lastUsedId);
    }

    it('falls back to the last used organization when it is still active', async () => {
      organizations.set([{ organizationId: lastUsedId, role: 'member', status: 'active' }]);
      const { router, context } = configure();
      remember();

      await router.navigateByUrl('/account');

      expect(context.organizationId()).toBeNull();
      expect(context.navigationOrganizationId()).toBe(lastUsedId);
      expect(context.navigationContext().organization).toEqual({
        organizationId: lastUsedId,
        role: 'member',
      });
    });

    it('has no organization when the last used one is suspended', async () => {
      organizations.set([{ organizationId: lastUsedId, role: 'member', status: 'suspended' }]);
      const { router, context } = configure();
      remember();

      await router.navigateByUrl('/account');

      expect(context.navigationOrganizationId()).toBeNull();
      expect(context.navigationContext().organization).toBeNull();
    });

    it('has no organization when the last used one is not in the account list', async () => {
      organizations.set([]);
      const { router, context } = configure();
      remember();

      await router.navigateByUrl('/account');

      expect(context.navigationOrganizationId()).toBeNull();
    });

    it('does not fall back outside the account area', async () => {
      organizations.set([{ organizationId: lastUsedId, role: 'member', status: 'active' }]);
      const { router, context } = configure();
      remember();

      await router.navigateByUrl('/organizations');

      expect(context.navigationOrganizationId()).toBeNull();
    });

    it('has no organization when none was used before', async () => {
      organizations.set([{ organizationId: lastUsedId, role: 'member', status: 'active' }]);
      const { router, context } = configure();

      await router.navigateByUrl('/account');

      expect(context.navigationOrganizationId()).toBeNull();
    });
  });
});
