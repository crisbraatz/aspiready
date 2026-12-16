import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import type { NavigationItem } from './navigation-item';
import { Navigation } from './navigation';
import { provideNavigation } from './provide-navigation';

const memberContext = {
  organization: { organizationId: 'org-1', role: 'member' },
  isPlatformAdministrator: false,
};

function item(id: string, order: number): NavigationItem {
  return { id, area: 'app', label: id, icon: 'person', path: id, order };
}

describe('provideNavigation', () => {
  it('registers the items of every call', () => {
    TestBed.configureTestingModule({
      providers: [
        provideNavigation(item('b', 20)),
        provideNavigation(item('a', 10), item('c', 30)),
      ],
    });

    const ids = TestBed.inject(Navigation)
      .itemsFor('app', memberContext)
      .map((found) => found.id);

    expect(ids).toEqual(['a', 'b', 'c']);
  });

  it('fails at startup when two calls register the same id', () => {
    TestBed.configureTestingModule({
      providers: [provideNavigation(item('a', 10)), provideNavigation(item('a', 20))],
    });

    expect(() => TestBed.inject(Navigation)).toThrow(/"a" is registered more than once/);
  });
});
