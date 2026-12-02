import { Routes } from '@angular/router';

export const signInRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@signIn.pageTitle:Sign in – aspiready`,
    loadComponent: () => import('./sign-in-page/sign-in-page').then((m) => m.SignInPage),
  },
  {
    path: 'code',
    title: $localize`:@@signIn.code.pageTitle:Enter your code – aspiready`,
    loadComponent: () =>
      import('./sign-in-code-page/sign-in-code-page').then((m) => m.SignInCodePage),
  },
  { path: '**', redirectTo: '' },
];
