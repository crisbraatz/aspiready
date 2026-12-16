import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Navigation } from '../../core/navigation/navigation';
import { provideNavigation } from '../../core/navigation/provide-navigation';
import { organizationNavigation } from './organizations.navigation';

function context(role: string) {
  return { organization: { organizationId: 'org-1', role }, isPlatformAdministrator: false };
}

describe('organizationNavigation', () => {
  function navigation(): Navigation {
    TestBed.configureTestingModule({ providers: [provideNavigation(...organizationNavigation)] });

    return TestBed.inject(Navigation);
  }

  it('shows Overview, Members and Settings to an administrator, in that order', () => {
    const ids = navigation()
      .itemsFor('app', context('administrator'))
      .map((item) => [item.id, item.path, item.order]);

    expect(ids).toEqual([
      ['organization-overview', '', 10],
      ['organization-members', 'members', 20],
      ['organization-settings', 'settings', 90],
    ]);
  });

  it('hides Settings from a member', () => {
    const ids = navigation()
      .itemsFor('app', context('member'))
      .map((item) => item.id);

    expect(ids).toEqual(['organization-overview', 'organization-members']);
  });

  it('hides Settings while the current organization is unknown', () => {
    const items = navigation().itemsFor('app', {
      organization: null,
      isPlatformAdministrator: false,
    });

    expect(items.map((item) => item.id)).toEqual([
      'organization-list',
      'organization-overview',
      'organization-members',
    ]);
  });

  it('shows the organization list only without an organization in context', () => {
    const ids = navigation()
      .itemsFor('app', context('member'))
      .map((item) => item.id);

    expect(ids).not.toContain('organization-list');
  });

  it('links the organization list to the application root without an organization', () => {
    const service = navigation();
    const [list] = service.itemsFor('app', { organization: null, isPlatformAdministrator: false });

    expect(service.commandsFor(list, null)).toEqual(['/organizations']);
  });

  it('marks the organization list as active only on /organizations', () => {
    const service = navigation();

    expect(service.activeItem('app', '/organizations')?.id).toBe('organization-list');
    expect(service.activeItem('app', '/organizations/org-1/configure')).toBeNull();
  });

  it('builds links under the organization', () => {
    const service = navigation();
    const [, members] = service.itemsFor('app', context('member'));

    expect(service.commandsFor(members, 'org-1')).toEqual(['/organizations', 'org-1', 'members']);
  });

  it.each([
    ['/organizations/org-1', 'organization-overview'],
    ['/organizations/org-1/members', 'organization-members'],
    ['/organizations/org-1/members/0193-a', 'organization-members'],
    ['/organizations/org-1/settings', 'organization-settings'],
  ])('marks %s as %s', (url, id) => {
    expect(navigation().activeItem('app', url)?.id).toBe(id);
  });
});
