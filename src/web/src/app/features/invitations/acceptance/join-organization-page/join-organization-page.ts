import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { roleLabel } from '../../../../shared/member-role/member-role';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { InvitationAcceptance } from '../invitation-acceptance';

type JoinState = 'checking' | 'signedOut' | 'ready' | 'wrongAccount' | 'error';

function normalizedEmail(email: string): string {
  return email.trim().toLowerCase();
}

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    MatButtonModule,
    MatProgressBarModule,
    RouterLink,
    SignedOutControls,
  ],
  selector: 'app-join-organization-page',
  templateUrl: './join-organization-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JoinOrganizationPage implements OnInit {
  private readonly router = inject(Router);

  protected readonly acceptance = inject(InvitationAcceptance);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly roleText = computed(() => roleLabel(this.acceptance.organizationRole()));
  protected readonly state = signal<JoinState>('checking');
  protected readonly working = signal(false);
  protected readonly failure = signal<string | null>(null);

  ngOnInit(): void {
    void this.check();
  }

  protected async check(): Promise<void> {
    this.state.set('checking');
    const account = await this.acceptance.currentAccount();

    switch (account.kind) {
      case 'signedOut':
        this.state.set('signedOut');
        return;
      case 'error':
        this.state.set('error');
        return;
      case 'signedIn':
        this.state.set(this.isInvitedAccount(account.email) ? 'ready' : 'wrongAccount');
    }
  }

  protected async join(): Promise<void> {
    if (this.working()) {
      return;
    }

    this.working.set(true);
    this.failure.set(null);
    const member = this.acceptance.memberInvitation();
    const outcome = await this.acceptance.join();

    switch (outcome.kind) {
      case 'joined':
        await this.router.navigate(
          member
            ? ['/organizations', outcome.organizationId]
            : ['/organizations', outcome.organizationId, 'configure'],
        );
        break;
      case 'wrongAccount':
        this.state.set('wrongAccount');
        break;
      case 'signedOut':
        this.state.set('signedOut');
        break;
      case 'link':
        await this.router.navigate(['/invitation']);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
    }

    this.working.set(false);
  }

  protected async signOut(): Promise<void> {
    if (this.working()) {
      return;
    }

    this.working.set(true);
    this.failure.set(null);

    if (await this.acceptance.signOut()) {
      this.state.set('signedOut');
    } else {
      this.failure.set(problemMessage('problem.generic'));
    }

    this.working.set(false);
  }

  private isInvitedAccount(email: string): boolean {
    const invited = this.acceptance.summary()?.email ?? '';

    return normalizedEmail(email) === normalizedEmail(invited);
  }
}
