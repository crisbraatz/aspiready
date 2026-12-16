import type { NavigationItem } from '../../core/navigation/navigation-item';

export const notesNavigation: readonly NavigationItem[] = [
  {
    id: 'organization-notes',
    area: 'app',
    label: $localize`:@@shell.nav.notes:Notes`,
    icon: 'stickyNote',
    path: 'notes',
    order: 30,
  },
];
