import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  input,
  linkedSignal,
  output,
  Signal,
  signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';

import { accountPhotoUrl } from '../account-photo/account-photo-url';
import { Avatar } from '../avatar/avatar';
import { readAsDataUrl } from '../image-funnel/data-url';
import { ImageFunnel } from '../image-funnel/image-funnel';
import { ProcessedImage } from '../image-funnel/process-image';
import { RateLimitNotice } from '../rate-limit-notice/rate-limit-notice';

type PhotoAnnouncement = 'ready' | 'removed' | null;

@Component({
  imports: [Avatar, MatButtonModule, MatProgressBarModule, RateLimitNotice],
  selector: 'app-photo-picker',
  templateUrl: './photo-picker.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-3' },
})
export class PhotoPicker {
  private readonly funnel = inject(ImageFunnel);
  private readonly injector = inject(Injector);

  readonly accountId = input<string | null>(null);
  readonly savedVersion = input<string | null>(null);
  readonly accountName = input<string | null>(null);
  readonly busy = input(false);
  readonly failure = input<string | null>(null);
  readonly rateLimitSeconds = input<number | null>(null);
  readonly photoChosen = output<ProcessedImage>();
  readonly photoRemoved = output();
  readonly rateLimitElapsed = output();

  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('fileInput');
  private readonly chooseButton: Signal<ElementRef<HTMLElement>> = viewChild.required(
    'chooseButton',
    { read: ElementRef },
  );

  protected readonly processing = signal(false);
  protected readonly undecodable = signal(false);
  protected readonly announcement = signal<PhotoAnnouncement>(null);
  protected readonly preview = linkedSignal<string | null, string | null>({
    source: () => this.savedVersion(),
    computation: () => null,
  });

  protected readonly photoUrl = computed(() => {
    const accountId = this.accountId();

    return (
      this.preview() ??
      (accountId === null ? null : accountPhotoUrl(accountId, this.savedVersion()))
    );
  });
  protected readonly hasPhoto = computed(() => this.photoUrl() !== null);
  protected readonly disabled = computed(() => this.processing() || this.busy());
  protected readonly announcementText = computed(() => {
    switch (this.announcement()) {
      case 'ready':
        return $localize`:@@photo.picker.ready:Photo ready`;
      case 'removed':
        return $localize`:@@photo.picker.removed:Photo removed`;
      case null:
        return null;
    }
  });
  protected readonly message = computed(() =>
    this.undecodable()
      ? $localize`:@@photo.picker.undecodable:We can't open that image. Choose a JPEG or PNG file.`
      : this.failure(),
  );

  discardPreview(): void {
    this.preview.set(null);
  }

  protected openFileDialog(): void {
    this.fileInput().nativeElement.click();
  }

  protected async choose(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    input.value = '';

    if (file === undefined) {
      return;
    }

    this.processing.set(true);
    this.undecodable.set(false);
    this.announcement.set(null);

    try {
      const processed = await this.funnel.process(file);
      this.preview.set(await readAsDataUrl(processed.blob));
      this.announcement.set('ready');
      this.photoChosen.emit(processed);
    } catch {
      this.undecodable.set(true);
    } finally {
      this.processing.set(false);
    }
  }

  protected remove(): void {
    this.preview.set(null);
    this.undecodable.set(false);
    this.announcement.set('removed');
    this.photoRemoved.emit();

    afterNextRender(
      () => {
        this.chooseButton().nativeElement.focus();
      },
      { injector: this.injector },
    );
  }
}
