import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: 'invitation',
    loadChildren: () =>
      import('./features/invitations/acceptance/invitation-acceptance.routes').then(
        (m) => m.invitationAcceptanceRoutes,
      ),
  },
];
