import { Routes } from '@angular/router';

import { PRODUCT_NAME } from '../../core/brand/product-name';
import { landingGuard } from './landing-guard';

export const landingRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@landing.pageTitle:${PRODUCT_NAME.display}:productName: – the SaaS foundation`,
    canActivate: [landingGuard],
    loadComponent: () => import('./landing-page/landing-page').then((m) => m.LandingPage),
  },
];
