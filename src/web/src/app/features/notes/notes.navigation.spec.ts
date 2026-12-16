import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Navigation } from '../../core/navigation/navigation';
import { provideNavigation } from '../../core/navigation/provide-navigation';
import { organizationNavigation } from '../organizations/organizations.navigation';
import { notesNavigation } from './notes.navigation';

function context(role: string) {
  return { organization: { organizationId: 'org-1', role }, isPlatformAdministrator: false };
}

describe('notesNavigation', () => {
  function navigation(): Navigation {
    TestBed.configureTestingModule({
      providers: [provideNavigation(...organizationNavigation, ...notesNavigation)],
    });

    return TestBed.inject(Navigation);
  }

  it('sits between Members and Settings for an administrator', () => {
    const ids = navigation()
      .itemsFor('app', context('administrator'))
      .map((item) => [item.id, item.order]);

    expect(ids).toEqual([
      ['organization-overview', 10],
      ['organization-members', 20],
      ['organization-notes', 30],
      ['organization-settings', 90],
    ]);
  });

  it('is visible to a member', () => {
    const ids = navigation()
      .itemsFor('app', context('member'))
      .map((item) => item.id);

    expect(ids).toContain('organization-notes');
  });

  it('builds the link under the organization with the stickyNote icon', () => {
    const service = navigation();
    const item = service
      .itemsFor('app', context('member'))
      .find((candidate) => candidate.id === 'organization-notes');

    expect(item?.icon).toBe('stickyNote');
    expect(item === undefined ? null : service.commandsFor(item, 'org-1')).toEqual([
      '/organizations',
      'org-1',
      'notes',
    ]);
  });

  it.each([
    '/organizations/org-1/notes',
    '/organizations/org-1/notes?page=2',
    '/organizations/org-1/notes/new',
    '/organizations/org-1/notes/0193-a',
    '/organizations/org-1/notes/0193-a/edit',
  ])('marks %s as the notes item', (url) => {
    expect(navigation().activeItem('app', url)?.id).toBe('organization-notes');
  });
});
