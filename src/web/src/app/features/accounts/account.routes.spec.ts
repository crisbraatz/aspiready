import { TestBed } from '@angular/core/testing';
import { provideRouter, Route, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { describe, expect, it } from 'vitest';

import { PRODUCT_NAME } from '../../core/brand/product-name';
import { accountRoutes } from './account.routes';

function child(path: string): Route {
  const area = accountRoutes[0];
  const found = area.children?.find((route) => route.path === path);

  if (found === undefined) {
    throw new Error(`Missing route ${path}`);
  }

  return found;
}

describe('accountRoutes', () => {
  it('guards the whole area with the signed-in and organization setup guards', () => {
    expect(accountRoutes[0].canActivate).toHaveLength(2);
  });

  it.each([
    ['profile', `Profile – ${PRODUCT_NAME.display}`],
    ['preferences', `Preferences – ${PRODUCT_NAME.display}`],
    ['security', `Security – ${PRODUCT_NAME.display}`],
  ])('titles the %s tab', (path, title) => {
    expect(child(path).title).toBe(title);
  });

  it('lazy loads a page for every tab', () => {
    for (const path of ['profile', 'preferences', 'security']) {
      expect(child(path).loadComponent).toBeTypeOf('function');
    }
  });

  it('redirects the area root and unknown paths to Profile', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: 'account',
            children: [
              ...(accountRoutes[0].children ?? []).map((route) =>
                route.redirectTo === undefined ? { path: route.path, children: [] } : route,
              ),
            ],
          },
        ]),
      ],
    });
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/account');
    expect(TestBed.inject(Router).url).toBe('/account/profile');

    await harness.navigateByUrl('/account/unknown/path');
    expect(TestBed.inject(Router).url).toBe('/account/profile');
  });
});
