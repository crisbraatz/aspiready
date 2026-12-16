import { ChangeDetectionStrategy, Component, computed, input, linkedSignal } from '@angular/core';

import { initialsOf } from '../initials/initials';

export type AvatarSize = 'small' | 'medium' | 'large';

interface AvatarDimensions {
  readonly pixels: number;
  readonly box: string;
}

const sizes: Readonly<Record<AvatarSize, AvatarDimensions>> = {
  small: { pixels: 32, box: 'size-8 text-xs/[17px]' },
  medium: { pixels: 40, box: 'size-10 text-sm/5' },
  large: { pixels: 64, box: 'size-16 text-2xl/8' },
};

@Component({
  selector: 'app-avatar',
  templateUrl: './avatar.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex shrink-0' },
})
export class Avatar {
  readonly name = input<string | null>(null);
  readonly photoUrl = input<string | null>(null);
  readonly label = input('');
  readonly size = input<AvatarSize>('medium');

  protected readonly failedUrl = linkedSignal<string | null, string | null>({
    source: () => this.photoUrl(),
    computation: () => null,
  });
  protected readonly shownUrl = computed(() =>
    this.photoUrl() === this.failedUrl() ? null : this.photoUrl(),
  );
  protected readonly initials = computed(() => initialsOf(this.name()));
  protected readonly pixels = computed(() => sizes[this.size()].pixels);
  protected readonly imageClasses = computed(
    () =>
      `rounded-full border border-outline-variant bg-surface object-cover ${sizes[this.size()].box}`,
  );
  protected readonly tileClasses = computed(
    () =>
      `inline-flex items-center justify-center rounded-full bg-secondary font-semibold text-on-secondary after:content-[attr(data-initials)] ${sizes[this.size()].box}`,
  );

  protected markFailed(): void {
    this.failedUrl.set(this.photoUrl());
  }
}
