import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  LOCALE_ID,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { OrganizationSetupNotice } from '../../../organizations/organization-setup-notice';
import { Organizations } from '../../../organizations/organizations';
import { AccountSecurity } from '../account-security';
import { RecoveryKeyDialogs } from '../recovery-key-dialogs';
import { describeSession } from '../session-label';
import { TotpDialogs } from '../totp-dialogs';

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    LanguageSelector,
    MatButtonModule,
    MatProgressBarModule,
    RouterLink,
  ],
  selector: 'app-security-page',
  templateUrl: './security-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SecurityPage implements OnInit {
  private readonly router = inject(Router);
  private readonly dialogs = inject(TotpDialogs);
  private readonly recoveryKeyDialogs = inject(RecoveryKeyDialogs);
  private readonly locale = inject(LOCALE_ID);
  private readonly injector = inject(Injector);
  private readonly setupNotice = inject(OrganizationSetupNotice);
  private readonly organizations = inject(Organizations);

  protected readonly security = inject(AccountSecurity);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  private readonly dateTime = new Intl.DateTimeFormat(this.locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
  private readonly date = new Intl.DateTimeFormat(this.locale, { dateStyle: 'medium' });
  private readonly devicesHeading = viewChild('devicesHeading', { read: ElementRef<HTMLElement> });
  private readonly turnOnButton = viewChild('turnOnButton', { read: ElementRef<HTMLElement> });
  private readonly turnOffButton = viewChild('turnOffButton', { read: ElementRef<HTMLElement> });
  private readonly generateKeyButton = viewChild('generateKeyButton', {
    read: ElementRef<HTMLElement>,
  });

  protected readonly rows = computed(() =>
    this.security.sessions().map((session) => {
      const label = describeSession(session);

      return {
        ...session,
        label,
        createdLabel: this.dateTime.format(new Date(session.createdAt)),
        lastUsedLabel: this.dateTime.format(new Date(session.lastUsedAt)),
        endLabel: $localize`:@@security.sessions.endLabel:End session: ${label}:label:`,
      };
    }),
  );
  protected readonly hasOtherSessions = computed(() =>
    this.security.sessions().some((session) => !session.isCurrent),
  );
  protected readonly recoveryKeyCreatedLabel = computed(() => {
    const createdAt = this.security.summary()?.recoveryKeyCreatedAt;

    return createdAt === null || createdAt === undefined
      ? null
      : this.date.format(new Date(createdAt));
  });
  protected readonly organizationConfigured = signal(this.setupNotice.take());
  protected readonly membersLink = signal<readonly string[] | null>(null);
  protected readonly busy = computed(() => this.security.pending() !== null);

  protected readonly resultMessage = computed(() => {
    const result = this.security.result();

    switch (result?.kind) {
      case 'sessionEnded':
        return $localize`:@@security.result.sessionEnded:Session ended.`;
      case 'otherSessionsEnded':
        return $localize`:@@security.result.otherSessionsEnded:Other sessions ended.`;
      case 'failed':
        return problemMessage(result.problemCode);
      case undefined:
        return null;
    }
  });

  ngOnInit(): void {
    void this.security.load();
    void this.findOrganizations();
  }

  private async findOrganizations(): Promise<void> {
    const organizations = await this.organizations.list();
    const active = (organizations ?? []).filter((organization) => organization.status === 'active');

    if (active.length === 1) {
      this.membersLink.set(['/organizations', active[0].organizationId, 'members']);
    } else if (active.length > 1) {
      this.membersLink.set(['/organizations']);
    }
  }

  protected load(): Promise<void> {
    return this.security.load();
  }

  protected async turnOn(): Promise<void> {
    await this.changeTotp(await this.dialogs.enable());
  }

  protected async turnOff(): Promise<void> {
    await this.changeTotp(await this.dialogs.disable());
  }

  protected async generateRecoveryKey(): Promise<void> {
    if (await this.recoveryKeyDialogs.regenerate()) {
      await this.security.refresh();
      this.focusAfterRender(this.generateKeyButton);
    }
  }

  protected async endSession(sessionId: string): Promise<void> {
    if (!this.busy()) {
      await this.security.endSession(sessionId);
      this.focusAfterRender(this.devicesHeading);
    }
  }

  protected async endOtherSessions(): Promise<void> {
    if (this.hasOtherSessions() && !this.busy()) {
      await this.security.endOtherSessions();
      this.focusAfterRender(this.devicesHeading);
    }
  }

  protected async signOut(): Promise<void> {
    if (!this.busy() && (await this.security.signOut())) {
      await this.router.navigate(['/sign-in']);
    }
  }

  private async changeTotp(changed: boolean): Promise<void> {
    if (changed) {
      await this.security.refresh();
      this.focusAfterRender(
        this.security.summary()?.totpEnabled === true ? this.turnOffButton : this.turnOnButton,
      );
    }
  }

  private focusAfterRender(target: () => ElementRef<HTMLElement> | undefined): void {
    afterNextRender(
      () => {
        target()?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }
}
