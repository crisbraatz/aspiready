import { Routes } from '@angular/router';

import { signedInGuard } from '../../core/auth/signed-in-guard';
import { organizationSetupGuard } from './organization-setup-guard';

export const organizationsRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@organizations.pageTitle:Organizations – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./organizations-page/organizations-page').then((m) => m.OrganizationsPage),
  },
  {
    path: ':organizationId',
    pathMatch: 'full',
    title: $localize`:@@organization.pageTitle.overview:Overview – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./overview/organization-overview-page/organization-overview-page').then(
        (m) => m.OrganizationOverviewPage,
      ),
  },
  {
    path: ':organizationId/settings',
    title: $localize`:@@organization.pageTitle.settings:Organization settings – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./settings/organization-settings-page/organization-settings-page').then(
        (m) => m.OrganizationSettingsPage,
      ),
  },
  {
    path: ':organizationId/members',
    pathMatch: 'full',
    title: $localize`:@@members.pageTitle:Members – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () => import('./members/members-page/members-page').then((m) => m.MembersPage),
  },
  {
    path: ':organizationId/members/:accountId',
    title: $localize`:@@members.detail.pageTitle:Member – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./members/member-detail-page/member-detail-page').then((m) => m.MemberDetailPage),
  },
  {
    path: ':organizationId/notes',
    loadChildren: () => import('../notes/notes.routes').then((m) => m.notesRoutes),
  },
  { path: '**', redirectTo: '' },
];
