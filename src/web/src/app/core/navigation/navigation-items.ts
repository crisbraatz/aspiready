import { InjectionToken } from '@angular/core';

import type { NavigationItem } from './navigation-item';

export const NAVIGATION_ITEMS = new InjectionToken<readonly (readonly NavigationItem[])[]>(
  'NAVIGATION_ITEMS',
);
