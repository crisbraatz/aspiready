import { Routes } from '@angular/router';

import { PRODUCT_NAME } from '../../../core/brand/product-name';

export const signInRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@signIn.pageTitle:Sign in – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () => import('./sign-in-page/sign-in-page').then((m) => m.SignInPage),
  },
  {
    path: 'code',
    title: $localize`:@@signIn.code.pageTitle:Enter your code – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./sign-in-code-page/sign-in-code-page').then((m) => m.SignInCodePage),
  },
  { path: '**', redirectTo: '' },
];
