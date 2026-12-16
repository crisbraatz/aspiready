import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type ShellPageWidth = 'wide' | 'table';

const maximumWidths: Readonly<Record<ShellPageWidth, string>> = {
  wide: 'max-w-180',
  table: 'max-w-240',
};

const cardClasses =
  'flex flex-col gap-4 rounded-card border border-outline-variant bg-surface-container p-5 text-on-surface md:p-6';

@Component({
  selector: 'app-shell-page',
  templateUrl: './shell-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class ShellPage {
  readonly width = input<ShellPageWidth>('table');
  readonly card = input(true);

  protected readonly frameClasses = computed(
    () => `flex w-full flex-col gap-6 p-4 md:p-6 ${maximumWidths[this.width()]}`,
  );
  protected readonly contentClasses = computed(() =>
    this.card() ? cardClasses : 'flex flex-col gap-6',
  );
}
