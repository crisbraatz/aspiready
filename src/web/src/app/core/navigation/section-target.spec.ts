import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { provideNavigation } from './provide-navigation';
import { SectionTarget } from './section-target';

function target(): SectionTarget {
  TestBed.configureTestingModule({
    providers: [
      provideNavigation(
        { id: 'overview', area: 'app', label: 'Overview', icon: 'person', path: '', order: 10 },
        {
          id: 'members',
          area: 'app',
          label: 'Members',
          icon: 'person',
          path: 'members',
          order: 20,
          matches: ['invitations'],
        },
        {
          id: 'settings',
          area: 'app',
          label: 'Settings',
          icon: 'person',
          path: 'settings',
          order: 90,
          visible: (context) => context.organization?.role === 'administrator',
        },
      ),
    ],
  });

  return TestBed.inject(SectionTarget);
}

const administrator = { organizationId: 'org-2', role: 'administrator' };
const member = { organizationId: 'org-2', role: 'member' };

describe('SectionTarget', () => {
  it('keeps the members section in the other organization', () => {
    expect(target().commandsFor('/organizations/org-1/members', member, false)).toEqual([
      '/organizations',
      'org-2',
      'members',
    ]);
  });

  it('maps a page under another prefix of Members to Members', () => {
    expect(
      target().commandsFor('/organizations/org-1/invitations/invitation-3', member, false),
    ).toEqual(['/organizations', 'org-2', 'members']);
  });

  it('keeps settings when the person administers the other organization', () => {
    expect(target().commandsFor('/organizations/org-1/settings', administrator, false)).toEqual([
      '/organizations',
      'org-2',
      'settings',
    ]);
  });

  it('opens the overview when settings is hidden for the other organization', () => {
    expect(target().commandsFor('/organizations/org-1/settings', member, false)).toEqual([
      '/organizations',
      'org-2',
    ]);
  });

  it.each(['/account/profile', '/organizations/org-1', '/organizations', '/platform/accounts'])(
    'opens the overview from %s',
    (url) => {
      expect(target().commandsFor(url, member, false)).toEqual(['/organizations', 'org-2']);
    },
  );
});
