import {
  HttpContextToken,
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { toReturnUrl } from './return-url';

export const skipAuthenticationRedirect = new HttpContextToken<boolean>(() => false);

const protectedPaths = [
  '/api/account',
  '/api/auth/sign-out',
  '/api/organizations',
  '/api/platform',
];

export const authenticationRedirectInterceptor: HttpInterceptorFn = (request, next) => {
  const router = inject(Router);
  const dialog = inject(MatDialog);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (isAuthenticationRequired(request, error) && !router.url.startsWith('/sign-in')) {
        const returnUrl = toReturnUrl(router.url);

        dialog.closeAll();

        void router.navigate(['/sign-in'], {
          queryParams: returnUrl === null ? {} : { returnUrl },
        });
      }

      return throwError(() => error);
    }),
  );
};

function isAuthenticationRequired(request: HttpRequest<unknown>, error: unknown): boolean {
  if (request.context.get(skipAuthenticationRedirect)) {
    return false;
  }

  if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
    return false;
  }

  const body: unknown = error.error;

  return (
    protectedPaths.some((path) => request.url.startsWith(path)) &&
    typeof body === 'object' &&
    body !== null &&
    'code' in body &&
    body.code === 'authentication.required'
  );
}
