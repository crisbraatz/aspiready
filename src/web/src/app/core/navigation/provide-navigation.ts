import {
  EnvironmentProviders,
  inject,
  makeEnvironmentProviders,
  provideEnvironmentInitializer,
} from '@angular/core';

import { Navigation } from './navigation';
import { NAVIGATION_ITEMS } from './navigation-items';
import type { NavigationItem } from './navigation-item';

export function provideNavigation(...items: readonly NavigationItem[]): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: NAVIGATION_ITEMS, useValue: items, multi: true },
    provideEnvironmentInitializer(() => {
      inject(Navigation);
    }),
  ]);
}
