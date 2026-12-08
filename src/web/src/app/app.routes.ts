import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: 'sign-in',
    loadChildren: () =>
      import('./features/accounts/sign-in/sign-in.routes').then((m) => m.signInRoutes),
  },
  {
    path: 'account',
    loadChildren: () =>
      import('./features/accounts/security/security.routes').then((m) => m.securityRoutes),
  },
  {
    path: 'organizations',
    loadChildren: () =>
      import('./features/organizations/organizations.routes').then((m) => m.organizationsRoutes),
  },
  {
    path: 'platform',
    loadChildren: () =>
      import('./features/platform/organizations/platform.routes').then((m) => m.platformRoutes),
  },
  {
    path: 'recovery',
    loadChildren: () =>
      import('./features/accounts/recovery/recovery.routes').then((m) => m.recoveryRoutes),
  },
  {
    path: 'invitation',
    loadChildren: () =>
      import('./features/invitations/acceptance/invitation-acceptance.routes').then(
        (m) => m.invitationAcceptanceRoutes,
      ),
  },
];
