import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type ChipTone = 'neutral' | 'primary' | 'secondary' | 'success' | 'error';

const toneClasses: Readonly<Record<ChipTone, string>> = {
  neutral: 'border-outline text-muted',
  primary: 'border-primary text-primary',
  secondary: 'border-secondary text-secondary',
  success: 'border-success text-success',
  error: 'border-error text-error',
};

@Component({
  selector: 'app-chip',
  template: '<ng-content />',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
})
export class Chip {
  readonly tone = input<ChipTone>('neutral');

  protected readonly classes = computed(
    () =>
      `inline-block shrink-0 rounded-full border px-3 text-sm/6 font-medium whitespace-nowrap ${toneClasses[this.tone()]}`,
  );
}
