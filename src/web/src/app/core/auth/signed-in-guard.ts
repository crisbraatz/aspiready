import { HttpContext } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../api/generated/account/account.service';
import { ProblemDetailsError } from '../http/problem-details-error';
import { skipAuthenticationRedirect } from './authentication-redirect-interceptor';
import { toReturnUrl } from './return-url';

export const signedInGuard: CanActivateFn = async (_route, state) => {
  const accounts = inject(AccountService);
  const router = inject(Router);

  try {
    await firstValueFrom(
      accounts.getAccountSecurity({
        context: new HttpContext().set(skipAuthenticationRedirect, true),
      }),
    );

    return true;
  } catch (error) {
    if (!(error instanceof ProblemDetailsError) || error.status !== 401) {
      return true;
    }

    const returnUrl = toReturnUrl(state.url);

    return router.createUrlTree(['/sign-in'], {
      queryParams: returnUrl === null ? {} : { returnUrl },
    });
  }
};
