import type { NavigationItem } from '../../core/navigation/navigation-item';
import { isAdministrator } from '../../shared/member-role/member-role';

export const organizationNavigation: readonly NavigationItem[] = [
  {
    id: 'organization-list',
    area: 'app',
    label: $localize`:@@shell.nav.organizations:Organizations`,
    icon: 'apartment',
    path: '',
    order: 5,
    global: true,
    visible: ({ organization }) => organization === null,
  },
  {
    id: 'organization-overview',
    area: 'app',
    label: $localize`:@@shell.nav.overview:Overview`,
    icon: 'home',
    path: '',
    order: 10,
  },
  {
    id: 'organization-members',
    area: 'app',
    label: $localize`:@@shell.nav.members:Members`,
    icon: 'group',
    path: 'members',
    order: 20,
  },
  {
    id: 'organization-settings',
    area: 'app',
    label: $localize`:@@shell.nav.settings:Settings`,
    icon: 'settings',
    path: 'settings',
    order: 90,
    visible: ({ organization }) => organization !== null && isAdministrator(organization.role),
  },
];
