import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import type { NavigationContext } from './navigation-context';
import type { NavigationItem } from './navigation-item';
import { NAVIGATION_ITEMS } from './navigation-items';
import { Navigation } from './navigation';

const administratorContext: NavigationContext = {
  organization: { organizationId: 'org-1', role: 'administrator' },
  isPlatformAdministrator: false,
};

const memberContext: NavigationContext = {
  organization: { organizationId: 'org-1', role: 'member' },
  isPlatformAdministrator: false,
};

const overview: NavigationItem = {
  id: 'overview',
  area: 'app',
  label: 'Overview',
  icon: 'person',
  path: '',
  order: 10,
};

function item(overrides: Partial<NavigationItem> & Pick<NavigationItem, 'id'>): NavigationItem {
  return { ...overview, ...overrides };
}

function createNavigation(...registrations: NavigationItem[][]): Navigation {
  TestBed.configureTestingModule({
    providers: registrations.map((items) => ({
      provide: NAVIGATION_ITEMS,
      useValue: items,
      multi: true,
    })),
  });

  return TestBed.inject(Navigation);
}

describe('Navigation', () => {
  it('flattens every registration and sorts by order', () => {
    const navigation = createNavigation(
      [item({ id: 'settings', path: 'settings', order: 90 })],
      [item({ id: 'overview' }), item({ id: 'members', path: 'members', order: 20 })],
    );

    const ids = navigation.itemsFor('app', administratorContext).map((found) => found.id);

    expect(ids).toEqual(['overview', 'members', 'settings']);
  });

  it('keeps the areas apart', () => {
    const navigation = createNavigation([
      item({ id: 'overview' }),
      item({ id: 'accounts', area: 'admin', path: 'accounts', order: 20 }),
    ]);

    expect(navigation.itemsFor('app', administratorContext).map((found) => found.id)).toEqual([
      'overview',
    ]);
    expect(navigation.itemsFor('admin', administratorContext).map((found) => found.id)).toEqual([
      'accounts',
    ]);
  });

  it('hides items whose visibility rule rejects the context', () => {
    const navigation = createNavigation([
      item({ id: 'overview' }),
      item({
        id: 'settings',
        path: 'settings',
        order: 90,
        visible: (context) => context.organization?.role === 'administrator',
      }),
    ]);

    expect(navigation.itemsFor('app', memberContext).map((found) => found.id)).toEqual([
      'overview',
    ]);
    expect(navigation.itemsFor('app', administratorContext).map((found) => found.id)).toEqual([
      'overview',
      'settings',
    ]);
  });

  it('returns no items without any registration', () => {
    TestBed.configureTestingModule({});

    expect(TestBed.inject(Navigation).itemsFor('app', memberContext)).toEqual([]);
  });

  it('rejects a duplicate id with a clear message', () => {
    expect(() =>
      createNavigation([item({ id: 'overview' })], [item({ id: 'overview', order: 20 })]),
    ).toThrow('Navigation item id "overview" is registered more than once.');
  });

  describe('activeItem', () => {
    const navigation = (): Navigation =>
      createNavigation([
        item({ id: 'overview' }),
        item({ id: 'members', path: 'members', order: 20, matches: ['invitations'] }),
        item({ id: 'settings', path: 'settings', order: 90 }),
        item({ id: 'organizations', area: 'admin', path: 'organizations' }),
      ]);

    it.each([
      ['/organizations/org-1', 'overview'],
      ['/organizations/org-1/', 'overview'],
      ['/organizations/org-1?notice=configured', 'overview'],
      ['/organizations/org-1/members', 'members'],
      ['/organizations/org-1/members/account-7#top', 'members'],
      ['/organizations/org-1/settings', 'settings'],
      ['/organizations/org-1/invitations/invitation-3', 'members'],
    ])('finds the app item for %s', (url, id) => {
      expect(navigation().activeItem('app', url)?.id).toBe(id);
    });

    it.each(['/organizations', '/organizations/org-1/configure', '/account/profile', '/platform'])(
      'finds no app item for %s',
      (url) => {
        expect(navigation().activeItem('app', url)).toBeNull();
      },
    );

    it('finds the admin item for nested pages', () => {
      expect(navigation().activeItem('admin', '/platform/organizations/org-1')?.id).toBe(
        'organizations',
      );
    });

    it('does not match a longer segment that only shares a prefix', () => {
      expect(navigation().activeItem('app', '/organizations/org-1/membership')).toBeNull();
    });
  });

  describe('commandsFor', () => {
    it('builds router commands from the organization id', () => {
      const navigation = createNavigation([]);

      expect(navigation.commandsFor(item({ id: 'members', path: 'members' }), 'org-1')).toEqual([
        '/organizations',
        'org-1',
        'members',
      ]);
      expect(navigation.commandsFor(item({ id: 'overview' }), 'org-1')).toEqual([
        '/organizations',
        'org-1',
      ]);
    });

    it('has no app command without an organization', () => {
      expect(createNavigation([]).commandsFor(item({ id: 'overview' }), null)).toBeNull();
    });

    it('builds admin commands under the platform base', () => {
      expect(
        createNavigation([]).commandsFor(
          item({ id: 'accounts', area: 'admin', path: 'accounts' }),
          null,
        ),
      ).toEqual(['/platform', 'accounts']);
    });
  });
});
