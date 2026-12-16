import { ChangeDetectionStrategy, Component, computed, input, linkedSignal } from '@angular/core';

import { Icon } from '../icon/icon';
import { initialsOf } from '../initials/initials';
import { organizationLogoUrl } from './organization-logo-url';

export type OrganizationLogoSize = 'small' | 'medium' | 'large';

interface LogoDimensions {
  readonly pixels: number;
  readonly box: string;
}

const sizes: Readonly<Record<OrganizationLogoSize, LogoDimensions>> = {
  small: { pixels: 32, box: 'size-8 text-xs/[17px]' },
  medium: { pixels: 40, box: 'size-10 text-sm/5' },
  large: { pixels: 64, box: 'size-16 text-2xl/8' },
};

@Component({
  imports: [Icon],
  selector: 'app-organization-logo',
  templateUrl: './organization-logo.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex shrink-0' },
})
export class OrganizationLogo {
  readonly organizationId = input<string | null>(null);
  readonly version = input<string | null>(null);
  readonly name = input<string | null>(null);
  readonly previewUrl = input<string | null>(null);
  readonly label = input('');
  readonly size = input<OrganizationLogoSize>('medium');

  private readonly imageUrl = computed(() => {
    const organizationId = this.organizationId();
    const version = this.version();

    if (this.previewUrl() !== null) {
      return this.previewUrl();
    }

    return organizationId === null || version === null
      ? null
      : organizationLogoUrl(organizationId, version);
  });

  protected readonly failedUrl = linkedSignal<string | null, string | null>({
    source: () => this.imageUrl(),
    computation: () => null,
  });
  protected readonly shownUrl = computed(() =>
    this.imageUrl() === this.failedUrl() ? null : this.imageUrl(),
  );
  protected readonly named = computed(() => (this.name()?.trim() ?? '') !== '');
  protected readonly initials = computed(() => initialsOf(this.name()));
  protected readonly pixels = computed(() => sizes[this.size()].pixels);
  protected readonly imageClasses = computed(
    () =>
      `rounded-control border border-outline-variant bg-surface object-contain ${sizes[this.size()].box}`,
  );
  protected readonly tileClasses = computed(
    () =>
      `inline-flex items-center justify-center rounded-control bg-secondary font-semibold text-on-secondary ${this.named() ? 'after:content-[attr(data-initials)]' : ''} ${sizes[this.size()].box}`,
  );

  protected markFailed(): void {
    this.failedUrl.set(this.imageUrl());
  }
}
