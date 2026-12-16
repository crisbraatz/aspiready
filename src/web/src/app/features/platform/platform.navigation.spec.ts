import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Navigation } from '../../core/navigation/navigation';
import { provideNavigation } from '../../core/navigation/provide-navigation';
import { platformNavigation } from './platform.navigation';

const administrator = { organization: null, isPlatformAdministrator: true };

describe('platformNavigation', () => {
  function navigation(): Navigation {
    TestBed.configureTestingModule({ providers: [provideNavigation(...platformNavigation)] });

    return TestBed.inject(Navigation);
  }

  it('registers Organizations then Accounts in the admin area', () => {
    const service = navigation();
    const items = service.itemsFor('admin', administrator);

    expect(items.map((item) => [item.id, item.path, item.order])).toEqual([
      ['platform-organizations', 'organizations', 10],
      ['platform-accounts', 'accounts', 20],
    ]);
    expect(service.itemsFor('app', administrator)).toEqual([]);
  });

  it('builds links under /platform', () => {
    const service = navigation();
    const [organizations] = service.itemsFor('admin', administrator);

    expect(service.commandsFor(organizations, null)).toEqual(['/platform', 'organizations']);
  });

  it.each([
    ['/platform/organizations', 'platform-organizations'],
    ['/platform/organizations/0193-a', 'platform-organizations'],
    ['/platform/accounts', 'platform-accounts'],
    ['/platform/accounts/0193-b', 'platform-accounts'],
  ])('marks %s as %s', (url, id) => {
    expect(navigation().activeItem('admin', url)?.id).toBe(id);
  });
});
