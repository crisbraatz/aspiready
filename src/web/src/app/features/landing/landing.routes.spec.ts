import { describe, expect, it } from 'vitest';

import { PRODUCT_NAME } from '../../core/brand/product-name';
import { landingGuard } from './landing-guard';
import { landingRoutes } from './landing.routes';

describe('landingRoutes', () => {
  it('guards the root address and shows a localized title', () => {
    expect(landingRoutes).toHaveLength(1);
    expect(landingRoutes[0]?.path).toBe('');
    expect(landingRoutes[0]?.pathMatch).toBe('full');
    expect(landingRoutes[0]?.canActivate).toEqual([landingGuard]);
    expect(landingRoutes[0]?.title).toBe(`${PRODUCT_NAME.display} – the SaaS foundation`);
  });

  it('loads the landing page on demand', async () => {
    const component = await landingRoutes[0]?.loadComponent?.();

    expect(component).toBeDefined();
  });
});
