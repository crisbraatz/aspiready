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
import { LanguageCode } from '../../../../core/language/language-code';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { ProcessedImage } from '../../../../shared/image-funnel/process-image';
import { LogoPicker } from '../../../../shared/logo-picker/logo-picker';
import { organizationNameForm } from '../../../../shared/organization-name/organization-name';
import {
  defaultRetrySeconds,
  RateLimitNotice,
} from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { OrganizationSetupNotice } from '../../organization-setup-notice';
import { Organizations } from '../../organizations';
import { PendingOrganizationName } from '../../pending-organization-name';

type ConfigurationState = 'loading' | 'ready' | 'notFound' | 'error';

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
    RateLimitNotice,
    RouterLink,
    StepProgress,
  ],
  selector: 'app-organization-configuration-page',
  templateUrl: './organization-configuration-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationConfigurationPage implements OnInit {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly organizations = inject(Organizations);
  private readonly setupNotice = inject(OrganizationSetupNotice);
  private readonly pendingName = inject(PendingOrganizationName);
  private readonly preference = inject(LanguagePreference);

  protected readonly localization = inject(LocalizationSettings);

  private readonly nameInput = viewChild(MatInput);
  private readonly logoPicker = viewChild(LogoPicker);

  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly showProgress = this.route.snapshot.queryParamMap.get('setup') === 'new';
  protected readonly state = signal<ConfigurationState>('loading');
  protected readonly organization = signal<OrganizationResponse | null>(null);
  protected readonly name = organizationNameForm();
  protected readonly pendingLogo = signal<ProcessedImage | null>(null);
  protected readonly submitting = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly logoFailure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly saveRateLimitSeconds = signal<number | null>(null);
  protected readonly canSkipLogo = computed(
    () => this.logoFailure() !== null || this.rateLimitSeconds() !== null,
  );

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const outcome = await this.organizations.load(this.organizationId);

    switch (outcome.kind) {
      case 'loaded':
        await this.show(outcome.organization);
        return;
      case 'notFound':
      case 'forbidden':
        this.state.set('notFound');
        return;
      case 'failed':
        this.state.set('error');
        break;
    }
  }

  protected save(event: Event): void {
    event.preventDefault();

    if (!this.submitting()) {
      this.name.submit(() => this.complete());
    }
  }

  protected continueWithoutLogo(): void {
    this.discardLogo();
    this.name.submit(() => this.complete());
  }

  protected chooseLogo(logo: ProcessedImage): void {
    this.pendingLogo.set(logo);
    this.clearLogoFailure();
  }

  protected discardLogo(): void {
    this.pendingLogo.set(null);
    this.logoPicker()?.discardPreview();
    this.clearLogoFailure();
  }

  protected switchLanguage(code: LanguageCode): void {
    this.pendingName.write(this.organizationId, this.name.model().name);
    this.preference.switchLanguage(code);
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected clearSaveRateLimit(): void {
    this.saveRateLimitSeconds.set(null);
  }

  private async show(organization: OrganizationResponse): Promise<void> {
    if (organization.status === 'active') {
      await this.router.navigate(['/organizations', this.organizationId, 'settings'], {
        replaceUrl: true,
      });

      return;
    }

    this.organization.set(organization);
    this.name.reset(this.pendingName.read(this.organizationId) ?? organization.name ?? '');
    this.state.set('ready');
  }

  private async complete(): Promise<void> {
    this.submitting.set(true);
    this.failure.set(null);
    this.saveRateLimitSeconds.set(null);
    this.clearLogoFailure();

    if (await this.saveLogo()) {
      await this.configure();
    }

    this.submitting.set(false);
  }

  private async saveLogo(): Promise<boolean> {
    const logo = this.pendingLogo();
    const organization = this.organization();

    if (logo === null || organization === null) {
      return true;
    }

    const outcome = await this.organizations.uploadLogo(
      this.organizationId,
      logo.blob,
      organization.version,
    );

    switch (outcome.kind) {
      case 'saved':
        this.pendingLogo.set(null);
        return true;
      case 'versionMismatch':
        await this.refreshVersion();
        this.logoFailure.set(problemMessage('organization.versionMismatch'));
        return false;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        return false;
      case 'failed':
        this.logoFailure.set(problemMessage(outcome.problemCode));
        return false;
    }
  }

  private async configure(): Promise<void> {
    const outcome = await this.organizations.configure(this.organizationId, this.name.cleanName());

    switch (outcome.kind) {
      case 'configured':
        this.pendingName.clear(this.organizationId);
        await this.continueAfterConfiguration();
        return;
      case 'alreadyConfigured':
        await this.router.navigate(['/organizations', this.organizationId, 'settings'], {
          replaceUrl: true,
        });
        return;
      case 'nameRejected':
        this.name.rejectWith(outcome.problemCode);
        this.nameInput()?.focus();
        return;
      case 'rateLimited':
        this.saveRateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        return;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }
  }

  private async continueAfterConfiguration(): Promise<void> {
    const next = await this.organizations.findNeedingConfiguration();

    if (next !== null) {
      await this.router.navigate(['/organizations', next.organizationId, 'configure']);

      return;
    }

    this.setupNotice.announce();
    await this.router.navigate(['/account', 'security']);
  }

  private async refreshVersion(): Promise<void> {
    const outcome = await this.organizations.load(this.organizationId);

    if (outcome.kind === 'loaded') {
      this.organization.set(outcome.organization);
    }
  }

  private clearLogoFailure(): void {
    this.logoFailure.set(null);
    this.rateLimitSeconds.set(null);
  }
}
