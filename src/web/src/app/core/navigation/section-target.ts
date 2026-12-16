import { inject, Injectable } from '@angular/core';

import type { NavigationOrganization } from './navigation-context';
import { Navigation } from './navigation';

@Injectable({ providedIn: 'root' })
export class SectionTarget {
  private readonly navigation = inject(Navigation);

  commandsFor(
    url: string,
    target: NavigationOrganization,
    isPlatformAdministrator: boolean,
  ): string[] {
    const visible = this.navigation.itemsFor('app', {
      organization: target,
      isPlatformAdministrator,
    });
    const active = this.navigation.activeItem('app', url);
    const section = visible.find((item) => item.id === active?.id);
    const destination = section ?? visible.find((item) => item.path === '');

    const commands =
      destination === undefined
        ? null
        : this.navigation.commandsFor(destination, target.organizationId);

    return commands ?? ['/organizations', target.organizationId];
  }
}
