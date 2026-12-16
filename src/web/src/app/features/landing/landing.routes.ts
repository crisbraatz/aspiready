import { Routes } from '@angular/router';

import { landingGuard } from './landing-guard';

export const landingRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@landing.pageTitle:aspiready – the SaaS foundation`,
    canActivate: [landingGuard],
    loadComponent: () => import('./landing-page/landing-page').then((m) => m.LandingPage),
  },
];
