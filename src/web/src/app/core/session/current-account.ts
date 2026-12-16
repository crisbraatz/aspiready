import { HttpContext } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../api/generated/account/account.service';
import { AccountSecurityResponse, ProfileResponse } from '../../api/generated/model';
import { skipAuthenticationRedirect } from '../auth/skip-authentication-redirect';

export type CurrentAccountState = 'idle' | 'loading' | 'ready' | 'error';

@Injectable({ providedIn: 'root' })
export class CurrentAccount {
  private readonly accounts = inject(AccountService);

  private readonly stateSignal = signal<CurrentAccountState>('idle');
  private readonly securitySignal = signal<AccountSecurityResponse | null>(null);
  private readonly profileSignal = signal<ProfileResponse | null>(null);

  private generation = 0;
  private pending: Promise<void> | null = null;

  readonly state = this.stateSignal.asReadonly();
  readonly name = computed(() => this.securitySignal()?.name ?? null);
  readonly email = computed(() => this.securitySignal()?.email ?? null);
  readonly isPlatformAdministrator = computed(
    () => this.securitySignal()?.isPlatformAdministrator ?? false,
  );
  readonly accountId = computed(() => this.profileSignal()?.accountId ?? null);
  readonly photoVersion = computed(() => this.profileSignal()?.photoVersion ?? null);

  load(): Promise<void> {
    if (this.stateSignal() === 'ready') {
      return Promise.resolve();
    }

    return this.pending ?? this.reload();
  }

  reload(): Promise<void> {
    this.pending = this.fetch().finally(() => {
      this.pending = null;
    });

    return this.pending;
  }

  clear(): void {
    this.generation++;
    this.pending = null;
    this.securitySignal.set(null);
    this.profileSignal.set(null);
    this.stateSignal.set('idle');
  }

  private async fetch(): Promise<void> {
    const generation = this.generation;
    const options = { context: new HttpContext().set(skipAuthenticationRedirect, true) };

    if (this.stateSignal() !== 'ready') {
      this.stateSignal.set('loading');
    }

    try {
      const [security, profile] = await Promise.all([
        firstValueFrom(this.accounts.getAccountSecurity(options)),
        firstValueFrom(this.accounts.getProfile(options)),
      ]);

      if (generation === this.generation) {
        this.securitySignal.set(security);
        this.profileSignal.set(profile);
        this.stateSignal.set('ready');
      }
    } catch {
      if (generation === this.generation && this.stateSignal() !== 'ready') {
        this.stateSignal.set('error');
      }
    }
  }
}
