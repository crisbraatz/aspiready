import {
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
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { toLanguageCode } from '../../../../core/language/language-code';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { focusHeadingAfterRender } from '../../../../shared/focus-on-render/focus-heading-after-render';
import { GrantCeremony } from '../../../../shared/grant-ceremony/grant-ceremony';
import { GrantedOutcome, GrantSteps } from '../../../../shared/grant-ceremony/grant-steps';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { AccountDeletion, DeletionBlocker, DeletionBlockersLoad } from '../account-deletion';
import { typedEmailForm } from './typed-email';

export interface DeleteAccountDialogData {
  readonly email: string;
}

type LoadState = 'loading' | 'failed' | 'ready';

interface BlockerView {
  readonly key: string;
  readonly text: string;
  readonly linkText: string;
  readonly link: readonly string[];
}

const action = 'account.delete';
const signedOutUrl = '/sign-in?notice=accountDeleted';

@Component({
  imports: [
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    RateLimitNotice,
    RouterLink,
  ],
  providers: [GrantCeremony],
  selector: 'app-delete-account-dialog',
  templateUrl: './delete-account-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeleteAccountDialog implements OnInit {
  protected readonly data = inject<DeleteAccountDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<DeleteAccountDialog>>(MatDialogRef);
  private readonly deletion = inject(AccountDeletion);
  private readonly languagePreference = inject(LanguagePreference);
  private readonly localeId = inject(LOCALE_ID);
  private readonly injector = inject(Injector);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly input = viewChild(MatInput);
  private readonly working = signal(false);
  private grantId: string | null = null;

  protected readonly authenticatorCode = totpCodeForm();
  protected readonly confirmation = typedEmailForm(this.data.email);
  private readonly steps = new GrantSteps<'confirm'>({
    action,
    code: this.authenticatorCode,
    heading: this.heading,
    codeInput: this.input,
    onGranted: (grantId) => this.openConfirmation(grantId),
  });

  protected readonly genericFailure = problemMessage('problem.generic');
  protected readonly loadState = signal<LoadState>('loading');
  protected readonly blockers = signal<readonly BlockerView[]>([]);
  protected readonly step = this.steps.step;
  protected readonly busy = computed(() => this.steps.busy() || this.working());
  protected readonly noticeMessage = this.steps.noticeMessage;
  protected readonly attemptsRemaining = this.steps.attemptsRemaining;
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly canDelete = computed(() => this.confirmation.matches() && !this.busy());
  protected readonly title = computed(() => {
    if (this.blockers().length > 0) {
      return $localize`:@@accountDeletion.dialog.blocked.title:You can't delete your account yet`;
    }

    return this.step() === 'confirm'
      ? $localize`:@@accountDeletion.dialog.confirm.title:Confirm the deletion`
      : $localize`:@@accountDeletion.dialog.title:Delete account`;
  });

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loadState.set('loading');
    this.failure.set(null);

    this.show(await this.deletion.blockers());

    focusHeadingAfterRender(this.injector, this.heading);
  }

  protected usePasskey(): Promise<void> {
    return this.steps.usePasskey();
  }

  protected continueWithCode(event: Event): void {
    event.preventDefault();
    this.steps.submitCode();
  }

  protected async confirmDeletion(event: Event): Promise<void> {
    event.preventDefault();

    if (!this.canDelete()) {
      return;
    }

    const grantId = this.grantId;

    if (grantId === null) {
      this.restart();

      return;
    }

    this.working.set(true);
    this.failure.set(null);
    this.rateLimitSeconds.set(null);

    const outcome = await this.deletion.delete(grantId, this.confirmation.typed());

    switch (outcome.kind) {
      case 'deleted':
        this.languagePreference.openInLanguage(toLanguageCode(this.localeId), signedOutUrl);
        return;
      case 'blocked':
        await this.load();
        break;
      case 'emailMismatch':
        this.failure.set(problemMessage('account.deletion.emailMismatch'));
        this.input()?.focus();
        break;
      case 'expired':
        this.restart();
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected close(): void {
    this.dialogRef.close();
  }

  private show(load: DeletionBlockersLoad): void {
    if (load.kind !== 'loaded') {
      this.loadState.set('failed');

      return;
    }

    this.blockers.set(load.blockers.map(blockerViewOf));
    this.loadState.set('ready');
  }

  private openConfirmation(grantId: string): Promise<GrantedOutcome> {
    this.grantId = grantId;
    this.steps.moveTo('confirm');

    return Promise.resolve('done');
  }

  private restart(): void {
    this.grantId = null;
    this.confirmation.model.set({ email: '' });
    this.steps.restart();
  }
}

function blockerViewOf(blocker: DeletionBlocker): BlockerView {
  if (blocker.kind === 'platformAdministrator') {
    return {
      key: 'platform',
      text: $localize`:@@accountDeletion.blocker.platform:You are the only platform administrator.`,
      linkText: $localize`:@@accountDeletion.blocker.platform.link:Open platform accounts`,
      link: ['/platform', 'accounts'],
    };
  }

  const name = blocker.organizationName;
  const organizationId = blocker.organizationId;
  const opensMembers = blocker.organizationStatus === 'active' && organizationId !== null;

  return {
    key: organizationId ?? 'organization',
    text:
      name === null
        ? $localize`:@@accountDeletion.blocker.organization.unnamed:You are the only administrator of an organization that isn't named yet.`
        : $localize`:@@accountDeletion.blocker.organization:You are the only administrator of ${name}:organization:.`,
    linkText:
      opensMembers && name !== null
        ? $localize`:@@accountDeletion.blocker.organization.members:Open ${name}:organization: members`
        : $localize`:@@accountDeletion.blocker.organization.list:Open your organizations`,
    link: opensMembers ? ['/organizations', organizationId, 'members'] : ['/organizations'],
  };
}
