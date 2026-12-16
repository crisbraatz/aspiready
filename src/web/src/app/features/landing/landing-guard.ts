import { HttpContext } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../api/generated/account/account.service';
import { skipAuthenticationRedirect } from '../../core/auth/skip-authentication-redirect';
import { SignedInDestination } from '../../core/navigation/signed-in-destination';

export const landingGuard: CanActivateFn = async () => {
  const accounts = inject(AccountService);
  const destination = inject(SignedInDestination);
  const router = inject(Router);

  try {
    await firstValueFrom(
      accounts.getAccountSecurity({
        context: new HttpContext().set(skipAuthenticationRedirect, true),
      }),
    );

    return router.parseUrl(await destination.resolve());
  } catch {
    return true;
  }
};
