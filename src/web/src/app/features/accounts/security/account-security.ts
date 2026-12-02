import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { AuthenticationService } from '../../../api/generated/authentication/authentication.service';
import { AccountSecurityResponse, DeviceSessionResponse } from '../../../api/generated/model';
import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { problemCodeOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';

export type SecurityState = 'loading' | 'ready' | 'error';

export type SecurityResult =
  | { readonly kind: 'sessionEnded' }
  | { readonly kind: 'otherSessionsEnded' }
  | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

@Injectable({ providedIn: 'root' })
export class AccountSecurity {
  private readonly accounts = inject(AccountService);
  private readonly authentication = inject(AuthenticationService);

  private readonly stateSignal = signal<SecurityState>('loading');
  private readonly summarySignal = signal<AccountSecurityResponse | null>(null);
  private readonly sessionsSignal = signal<readonly DeviceSessionResponse[]>([]);
  private readonly resultSignal = signal<SecurityResult | null>(null);
  private readonly pendingSignal = signal<string | null>(null);

  readonly state = this.stateSignal.asReadonly();
  readonly summary = this.summarySignal.asReadonly();
  readonly sessions = this.sessionsSignal.asReadonly();
  readonly result = this.resultSignal.asReadonly();
  readonly pending = this.pendingSignal.asReadonly();

  async load(): Promise<void> {
    this.stateSignal.set('loading');
    this.resultSignal.set(null);

    try {
      await this.fetch();
      this.stateSignal.set('ready');
    } catch {
      this.stateSignal.set('error');
    }
  }

  async refresh(): Promise<void> {
    try {
      await this.fetch();
    } catch (error) {
      this.resultSignal.set({ kind: 'failed', problemCode: problemCodeOf(error) });
    }
  }

  async endSession(sessionId: string): Promise<void> {
    this.pendingSignal.set(sessionId);

    try {
      await firstValueFrom(this.accounts.endSession(sessionId));
      this.resultSignal.set({ kind: 'sessionEnded' });
    } catch (error) {
      if (error instanceof ProblemDetailsError && error.code === 'session.notFound') {
        this.resultSignal.set({ kind: 'sessionEnded' });
      } else {
        this.resultSignal.set({ kind: 'failed', problemCode: problemCodeOf(error) });
      }
    }

    await this.refresh();
    this.pendingSignal.set(null);
  }

  async endOtherSessions(): Promise<void> {
    this.pendingSignal.set('others');

    try {
      await firstValueFrom(this.accounts.endOtherSessions());
      this.resultSignal.set({ kind: 'otherSessionsEnded' });
    } catch (error) {
      this.resultSignal.set({ kind: 'failed', problemCode: problemCodeOf(error) });
    }

    await this.refresh();
    this.pendingSignal.set(null);
  }

  async signOut(): Promise<boolean> {
    this.pendingSignal.set('sign-out');

    try {
      await firstValueFrom(this.authentication.signOut());

      return true;
    } catch (error) {
      this.resultSignal.set({ kind: 'failed', problemCode: problemCodeOf(error) });
      this.pendingSignal.set(null);

      return false;
    }
  }

  private async fetch(): Promise<void> {
    const [summary, sessions] = await Promise.all([
      firstValueFrom(this.accounts.getAccountSecurity()),
      firstValueFrom(this.accounts.listSessions()),
    ]);
    this.summarySignal.set(summary);
    this.sessionsSignal.set(sessions);
  }
}
