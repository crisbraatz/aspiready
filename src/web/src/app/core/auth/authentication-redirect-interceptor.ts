import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject, Injector } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { SessionReset } from '../session/session-reset';
import { toReturnUrl } from './return-url';
import { skipAuthenticationRedirect } from './skip-authentication-redirect';

const protectedPaths = [
  '/api/account',
  '/api/auth/sign-out',
  '/api/organizations',
  '/api/platform',
];

export const authenticationRedirectInterceptor: HttpInterceptorFn = (request, next) => {
  const router = inject(Router);
  const injector = inject(Injector);
  const sessionReset = inject(SessionReset);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (isAuthenticationRequired(request, error) && !router.url.startsWith('/sign-in')) {
        void redirectToSignIn(router, injector, sessionReset);
      }

      return throwError(() => error);
    }),
  );
};

async function redirectToSignIn(
  router: Router,
  injector: Injector,
  sessionReset: SessionReset,
): Promise<void> {
  const returnUrl = toReturnUrl(router.url);

  sessionReset.clear();
  await closeDialogsLazily(injector).catch(() => undefined);
  await router.navigate(['/sign-in'], {
    queryParams: returnUrl === null ? {} : { returnUrl },
  });
}

async function closeDialogsLazily(injector: Injector): Promise<void> {
  const { MatDialog } = await import('@angular/material/dialog');

  injector.get(MatDialog).closeAll();
}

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
