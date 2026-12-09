import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { OrganizationResponse } from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { ProcessedImage } from '../../../../shared/image-funnel/process-image';
import { LogoPicker } from '../../../../shared/logo-picker/logo-picker';
import { OrganizationLogo } from '../../../../shared/organization-logo/organization-logo';
import { organizationNameForm } from '../../../../shared/organization-name/organization-name';
import {
  defaultRetrySeconds,
  RateLimitNotice,
} from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { LogoOutcome, Organizations } from '../../organizations';

type SettingsState = 'loading' | 'ready' | 'forbidden' | 'error';

type SettingsMessage = 'nameSaved' | 'logoSaved' | 'logoRemoved';

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    FormField,
    LanguageSelector,
    LogoPicker,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    OrganizationLogo,
    RateLimitNotice,
    RouterLink,
  ],
  selector: 'app-organization-settings-page',
  templateUrl: './organization-settings-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationSettingsPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly organizations = inject(Organizations);
  private readonly notice = inject(OrganizationAccessNotice);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  private readonly nameInput = viewChild(MatInput);
  private readonly logoPicker = viewChild(LogoPicker);

  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly state = signal<SettingsState>('loading');
  protected readonly organization = signal<OrganizationResponse | null>(null);
  protected readonly name = organizationNameForm();
  protected readonly working = signal(false);
  protected readonly message = signal<SettingsMessage | null>(null);
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'nameSaved':
        return $localize`:@@organization.settings.nameSaved:Name saved.`;
      case 'logoSaved':
        return $localize`:@@organization.settings.logoSaved:Logo saved.`;
      case 'logoRemoved':
        return $localize`:@@organization.settings.logoRemoved:Logo removed.`;
      case null:
        return null;
    }
  });
  protected readonly failure = signal<string | null>(null);
  protected readonly logoFailure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly nameRateLimitSeconds = signal<number | null>(null);

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const outcome = await this.organizations.load(this.organizationId);

    if (outcome.kind === 'loaded') {
      this.show(outcome.organization);
      this.state.set('ready');

      return;
    }

    if (outcome.kind === 'notFound') {
      await this.notice.leave(this.router);

      return;
    }

    this.state.set(outcome.kind === 'failed' ? 'error' : outcome.kind);
  }

  protected saveName(event: Event): void {
    event.preventDefault();

    if (!this.working()) {
      this.name.submit(() => this.rename());
    }
  }

  protected async uploadLogo(logo: ProcessedImage): Promise<void> {
    const organization = this.organization();

    if (organization !== null && !this.working()) {
      await this.changeLogo(
        () => this.organizations.uploadLogo(this.organizationId, logo.blob, organization.version),
        'logoSaved',
      );
    }
  }

  protected async removeLogo(): Promise<void> {
    const organization = this.organization();

    if (organization !== null && !this.working()) {
      await this.changeLogo(
        () => this.organizations.removeLogo(this.organizationId, organization.version),
        'logoRemoved',
      );
    }
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected clearNameRateLimit(): void {
    this.nameRateLimitSeconds.set(null);
  }

  private async rename(): Promise<void> {
    const organization = this.organization();

    if (organization === null) {
      return;
    }

    this.begin();
    const outcome = await this.organizations.rename(
      this.organizationId,
      this.name.cleanName(),
      organization.version,
    );

    switch (outcome.kind) {
      case 'renamed':
        await this.reload(false);
        this.message.set('nameSaved');
        break;
      case 'nameRejected':
        this.name.rejectWith(outcome.problemCode);
        this.nameInput()?.focus();
        break;
      case 'versionMismatch':
        await this.reload(true);
        this.failure.set(problemMessage('organization.versionMismatch'));
        break;
      case 'rateLimited':
        this.nameRateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  private async changeLogo(
    action: () => Promise<LogoOutcome>,
    success: SettingsMessage,
  ): Promise<void> {
    this.begin();
    const outcome = await action();

    switch (outcome.kind) {
      case 'saved':
        await this.reload(false);
        this.message.set(success);
        break;
      case 'versionMismatch':
        this.logoPicker()?.discardPreview();
        await this.reload(true);
        this.logoFailure.set(problemMessage('organization.versionMismatch'));
        break;
      case 'rateLimited':
        this.logoPicker()?.discardPreview();
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.logoPicker()?.discardPreview();
        this.logoFailure.set(problemMessage(outcome.problemCode));
    }

    this.working.set(false);
  }

  private begin(): void {
    this.working.set(true);
    this.message.set(null);
    this.failure.set(null);
    this.logoFailure.set(null);
    this.rateLimitSeconds.set(null);
    this.nameRateLimitSeconds.set(null);
  }

  private async reload(resetName: boolean): Promise<void> {
    const outcome = await this.organizations.load(this.organizationId);

    if (outcome.kind === 'notFound') {
      await this.notice.leave(this.router);

      return;
    }

    if (outcome.kind !== 'loaded') {
      return;
    }

    this.organization.set(outcome.organization);

    if (resetName) {
      this.name.reset(outcome.organization.name ?? '');
    }
  }

  private show(organization: OrganizationResponse): void {
    this.organization.set(organization);
    this.name.reset(organization.name ?? '');
  }
}
