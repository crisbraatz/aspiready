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
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';

import { ProfileResponse } from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { CurrentAccount } from '../../../../core/session/current-account';
import { openDialog } from '../../../../shared/dialog/open-dialog';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { ProcessedImage } from '../../../../shared/image-funnel/process-image';
import { PhotoPicker } from '../../../../shared/photo-picker/photo-picker';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { accountNameForm } from '../account-name';
import { ChangeEmailDialog } from '../change-email-dialog/change-email-dialog';
import {
  DeleteAccountDialog,
  DeleteAccountDialogData,
} from '../delete-account-dialog/delete-account-dialog';
import { PhotoOutcome, Profile } from '../profile';

type ProfileState = 'loading' | 'ready' | 'error';
type ProfileMessage = 'nameSaved' | 'photoSaved' | 'photoRemoved' | 'emailChanged';

const changedElsewhere = $localize`:@@profile.changedElsewhere:Your profile changed in another tab or on another device. We loaded the latest version. Review it and try again.`;

@Component({
  imports: [
    FocusOnRender,
    FormField,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    PhotoPicker,
    RateLimitNotice,
  ],
  selector: 'app-profile-page',
  templateUrl: './profile-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-6' },
})
export class ProfilePage implements OnInit {
  private readonly profiles = inject(Profile);
  private readonly currentAccount = inject(CurrentAccount);
  private readonly dialog = inject(MatDialog);
  private readonly nameInput = viewChild(MatInput);
  private readonly photoPicker = viewChild(PhotoPicker);

  protected readonly state = signal<ProfileState>('loading');
  protected readonly profile = signal<ProfileResponse | null>(null);
  protected readonly name = accountNameForm();
  protected readonly working = signal(false);
  protected readonly saved = signal<ProfileMessage | null>(null);
  protected readonly savedText = computed(() => {
    switch (this.saved()) {
      case 'nameSaved':
        return $localize`:@@profile.name.saved:Name saved.`;
      case 'photoSaved':
        return $localize`:@@profile.photo.saved:Photo saved.`;
      case 'photoRemoved':
        return $localize`:@@profile.photo.removed:Photo removed.`;
      case 'emailChanged':
        return $localize`:@@profile.email.changed:E-mail changed.`;
      case null:
        return null;
    }
  });
  protected readonly failure = signal<string | null>(null);
  protected readonly photoFailure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly photoRateLimitSeconds = signal<number | null>(null);

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');

    if (!(await this.refresh(true))) {
      this.state.set('error');

      return;
    }

    this.state.set('ready');
  }

  protected saveName(event: Event): void {
    event.preventDefault();

    if (this.working()) {
      return;
    }

    this.saved.set(null);
    this.name.submit(() => this.rename());
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected clearPhotoRateLimit(): void {
    this.photoRateLimitSeconds.set(null);
  }

  protected async changeEmail(): Promise<void> {
    this.saved.set(null);

    if ((await openDialog<boolean>(this.dialog, ChangeEmailDialog)) !== true) {
      return;
    }

    await this.refresh(false);
    void this.currentAccount.reload();
    this.saved.set('emailChanged');
  }

  protected async deleteAccount(): Promise<void> {
    const current = this.profile();

    if (current === null) {
      return;
    }

    const data: DeleteAccountDialogData = { email: current.email };

    await openDialog<undefined>(this.dialog, DeleteAccountDialog, data);
  }

  protected async uploadPhoto(photo: ProcessedImage): Promise<void> {
    await this.changePhoto(
      (version) => this.profiles.uploadPhoto(photo.blob, version),
      'photoSaved',
    );
  }

  protected async removePhoto(): Promise<void> {
    await this.changePhoto((version) => this.profiles.removePhoto(version), 'photoRemoved');
  }

  private async rename(): Promise<void> {
    const current = this.profile();

    if (current === null) {
      return;
    }

    this.working.set(true);
    this.failure.set(null);
    this.rateLimitSeconds.set(null);

    const outcome = await this.profiles.changeName(this.name.cleanName(), current.version);

    switch (outcome.kind) {
      case 'changed':
        await this.refresh(true);
        void this.currentAccount.reload();
        this.saved.set('nameSaved');
        break;
      case 'nameRejected':
        this.name.rejectWith(outcome.problemCode);
        this.nameInput()?.focus();
        break;
      case 'versionMismatch':
        await this.refresh(true);
        this.failure.set(changedElsewhere);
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

  private async changePhoto(
    action: (version: number | string) => Promise<PhotoOutcome>,
    savedMessage: ProfileMessage,
  ): Promise<void> {
    const current = this.profile();

    if (current === null || this.working()) {
      return;
    }

    this.working.set(true);
    this.failure.set(null);
    this.saved.set(null);
    this.photoFailure.set(null);
    this.photoRateLimitSeconds.set(null);

    const outcome = await action(current.version);

    switch (outcome.kind) {
      case 'saved':
        await this.refresh(false);
        void this.currentAccount.reload();
        this.saved.set(savedMessage);
        break;
      case 'versionMismatch':
        this.photoPicker()?.discardPreview();
        await this.refresh(true);
        this.failure.set(changedElsewhere);
        break;
      case 'rateLimited':
        this.photoPicker()?.discardPreview();
        this.photoRateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.photoPicker()?.discardPreview();
        this.photoFailure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  private async refresh(resetName: boolean): Promise<boolean> {
    const outcome = await this.profiles.load();

    if (outcome.kind !== 'loaded') {
      return false;
    }

    this.profile.set(outcome.profile);

    if (resetName) {
      this.name.reset(outcome.profile.name);
    }

    return true;
  }
}
