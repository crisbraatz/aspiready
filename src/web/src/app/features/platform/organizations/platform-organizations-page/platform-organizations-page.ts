import { Clipboard } from '@angular/cdk/clipboard';
import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  LOCALE_ID,
  OnInit,
  signal,
  Signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';

import { PlatformOrganizationResponse } from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../../shared/icon/icon';
import { OrganizationLogo } from '../../../../shared/organization-logo/organization-logo';
import {
  defaultRetrySeconds,
  RateLimitNotice,
} from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { openSecurityDialog } from '../../../accounts/security/security-dialog-config';
import { CancelInvitationDialog } from '../cancel-invitation-dialog/cancel-invitation-dialog';
import { ChangeResponsibleDialog } from '../change-responsible-dialog/change-responsible-dialog';
import { CreateOrganizationDialog } from '../create-organization-dialog/create-organization-dialog';
import { InvitationTarget } from '../invitation-target';
import { platformPageSize, PlatformOrganizations } from '../platform-organizations';

type PlatformState = 'loading' | 'ready' | 'forbidden' | 'error';

type PlatformStatus = 'preparing' | 'needsConfiguration' | 'active' | 'suspended';

type PageMessage = 'created' | 'resent' | 'changed' | 'cancelled' | 'copied';

const refreshMilliseconds = 5000;

function statusOf(organization: PlatformOrganizationResponse): PlatformStatus {
  switch (organization.status) {
    case 'preparing':
      return 'preparing';
    case 'needsConfiguration':
      return 'needsConfiguration';
    case 'suspended':
      return 'suspended';
    case 'active':
      return 'active';
    default:
      return 'preparing';
  }
}

function emailParts(email: string | null): readonly string[] {
  return email?.split(/(?<=[.@])/u) ?? [];
}

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    Icon,
    LanguageSelector,
    MatButtonModule,
    MatMenuModule,
    MatProgressBarModule,
    MatTooltipModule,
    OrganizationLogo,
    RateLimitNotice,
    RouterLink,
  ],
  selector: 'app-platform-organizations-page',
  templateUrl: './platform-organizations-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:visibilitychange)': 'visibilityChanged()' },
})
export class PlatformOrganizationsPage implements OnInit {
  private readonly document = inject(DOCUMENT);
  private readonly dialog = inject(MatDialog);
  private readonly clipboard = inject(Clipboard);
  private readonly platform = inject(PlatformOrganizations);
  private readonly injector = inject(Injector);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  private readonly locale = inject(LOCALE_ID);
  private readonly date = new Intl.DateTimeFormat(this.locale, { dateStyle: 'medium' });
  private readonly heading: Signal<ElementRef<HTMLElement> | undefined> = viewChild('heading', {
    read: ElementRef,
  });

  private refreshTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly state = signal<PlatformState>('loading');
  protected readonly items = signal<readonly PlatformOrganizationResponse[]>([]);
  protected readonly page = signal(1);
  protected readonly total = signal(0);
  protected readonly allowMultiple = signal(true);
  protected readonly working = signal(false);
  protected readonly message = signal<PageMessage | null>(null);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected readonly rows = computed(() =>
    this.items().map((organization) => {
      const label = organization.name ?? organization.databaseName;

      return {
        ...organization,
        label,
        copyLabel: $localize`:@@platform.organizations.copyLabel:Copy database name of ${label}:label:`,
        manageLabel: $localize`:@@platform.organizations.manageLabel:Manage invitation for ${label}:label:`,
        preparingLabel: $localize`:@@platform.organizations.preparingLabel:Preparing the database of ${label}:label:`,
        statusKind: statusOf(organization),
        emailParts: emailParts(organization.responsibleEmail),
        createdText: this.date.format(new Date(organization.createdAt)),
        canCancel: organization.invitationManageable && organization.responsibleEmail !== null,
        target: {
          organizationId: organization.organizationId,
          label,
          email: organization.responsibleEmail,
        },
      };
    }),
  );
  protected readonly hasPrevious = computed(() => this.page() > 1);
  protected readonly hasNext = computed(() => this.page() * platformPageSize < this.total());
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'created':
        return $localize`:@@platform.organizations.created:Organization created. We'll e-mail the invitation as soon as its database is ready.`;
      case 'resent':
        return $localize`:@@platform.organizations.resent:Invitation sent again.`;
      case 'changed':
        return $localize`:@@platform.organizations.changed:Invitation sent to the new address.`;
      case 'cancelled':
        return $localize`:@@platform.organizations.cancelled:Invitation cancelled.`;
      case 'copied':
        return $localize`:@@platform.organizations.copied:Database name copied.`;
      case null:
        return null;
    }
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.stopRefreshing();
    });
  }

  ngOnInit(): void {
    void this.load(1, false);
  }

  protected manageId(organizationId: string): string {
    return `manage-${organizationId}`;
  }

  protected async load(page: number, silent: boolean): Promise<void> {
    if (!silent) {
      this.state.set('loading');
    }

    const outcome = await this.platform.list(page);

    if (outcome.kind === 'loaded') {
      this.items.set(outcome.page.items);
      this.page.set(outcome.page.page);
      this.total.set(outcome.page.total);
      this.allowMultiple.set(outcome.page.allowMultiple);
      this.state.set('ready');
    } else if (!silent) {
      this.state.set(outcome.kind === 'forbidden' ? 'forbidden' : 'error');
    }

    this.scheduleRefresh();
  }

  protected goTo(page: number): Promise<void> {
    return this.load(page, true);
  }

  protected visibilityChanged(): void {
    if (this.document.visibilityState === 'visible' && this.hasPreparing()) {
      void this.load(this.page(), true);
    } else {
      this.stopRefreshing();
    }
  }

  protected async create(): Promise<void> {
    if (!this.allowMultiple()) {
      return;
    }

    const created = await openSecurityDialog(this.dialog, CreateOrganizationDialog);

    if (created) {
      this.message.set('created');
      await this.load(1, true);
    }
  }

  protected copy(databaseName: string): void {
    if (this.clipboard.copy(databaseName)) {
      this.message.set(null);
      afterNextRender(
        () => {
          this.message.set('copied');
        },
        { injector: this.injector },
      );
    }
  }

  protected async resend(row: InvitationTarget): Promise<void> {
    if (this.working()) {
      return;
    }

    this.working.set(true);
    this.failure.set(null);
    this.message.set(null);
    const outcome = await this.platform.resend(row.organizationId);
    this.working.set(false);

    switch (outcome.kind) {
      case 'done':
        this.message.set('resent');
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'emailRejected':
        this.failure.set(problemMessage('invitation.email.format'));
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    await this.load(this.page(), true);
    this.focusAction(row.organizationId);
  }

  protected async changeResponsible(row: InvitationTarget): Promise<void> {
    this.clearNotices();
    const changed = await openSecurityDialog(this.dialog, ChangeResponsibleDialog, row);

    if (changed) {
      this.message.set('changed');
    }

    await this.load(this.page(), true);
    this.focusAction(row.organizationId);
  }

  protected async cancelInvitation(row: InvitationTarget): Promise<void> {
    this.clearNotices();
    const cancelled = await openSecurityDialog(this.dialog, CancelInvitationDialog, row);

    if (cancelled) {
      this.message.set('cancelled');
    }

    await this.load(this.page(), true);
    this.focusAction(row.organizationId);
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  private clearNotices(): void {
    this.failure.set(null);
    this.message.set(null);
    this.rateLimitSeconds.set(null);
  }

  private hasPreparing(): boolean {
    return this.items().some((organization) => statusOf(organization) === 'preparing');
  }

  private scheduleRefresh(): void {
    this.stopRefreshing();

    if (this.hasPreparing() && this.document.visibilityState === 'visible') {
      this.refreshTimer = setTimeout(() => {
        void this.load(this.page(), true);
      }, refreshMilliseconds);
    }
  }

  private stopRefreshing(): void {
    if (this.refreshTimer !== null) {
      clearTimeout(this.refreshTimer);
      this.refreshTimer = null;
    }
  }

  private focusAction(organizationId: string): void {
    afterNextRender(
      () => {
        const action = this.document.getElementById(this.manageId(organizationId));

        (action ?? this.heading()?.nativeElement)?.focus();
      },
      { injector: this.injector },
    );
  }
}
