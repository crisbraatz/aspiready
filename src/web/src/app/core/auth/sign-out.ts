import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

import { AuthenticationService } from '../../api/generated/authentication/authentication.service';
import { problemCodeOf } from '../http/problem-code-of';
import { ProblemCode } from '../http/problem-messages';
import { SessionReset } from '../session/session-reset';

export type SignOutOutcome =
  { readonly kind: 'signedOut' } | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

@Injectable({ providedIn: 'root' })
export class SignOut {
  private readonly authentication = inject(AuthenticationService);
  private readonly router = inject(Router);
  private readonly sessionReset = inject(SessionReset);

  private readonly pendingSignal = signal(false);

  readonly pending = this.pendingSignal.asReadonly();

  async run(): Promise<SignOutOutcome> {
    this.pendingSignal.set(true);

    try {
      await firstValueFrom(this.authentication.signOut());
    } catch (error) {
      this.pendingSignal.set(false);

      return { kind: 'failed', problemCode: problemCodeOf(error) };
    }

    this.sessionReset.clear();
    await this.router.navigate(['/sign-in']);
    this.pendingSignal.set(false);

    return { kind: 'signedOut' };
  }
}
