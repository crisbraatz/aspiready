import type { NavigationItem } from '../../core/navigation/navigation-item';

export const platformNavigation: readonly NavigationItem[] = [
  {
    id: 'platform-organizations',
    area: 'admin',
    label: $localize`:@@shell.nav.platformOrganizations:Organizations`,
    icon: 'apartment',
    path: 'organizations',
    order: 10,
  },
  {
    id: 'platform-accounts',
    area: 'admin',
    label: $localize`:@@shell.nav.platformAccounts:Accounts`,
    icon: 'manageAccounts',
    path: 'accounts',
    order: 20,
  },
];
