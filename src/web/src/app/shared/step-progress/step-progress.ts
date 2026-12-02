import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

@Component({
  selector: 'app-step-progress',
  templateUrl: './step-progress.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-2' },
})
export class StepProgress {
  readonly current = input.required<number>();
  readonly total = input(3);

  protected readonly caption = computed(
    () =>
      $localize`:@@invitation.progress.step:Step ${this.current()}:current: of ${this.total()}:total:`,
  );
  protected readonly steps = computed(() =>
    Array.from({ length: this.total() }, (_, index) => index + 1),
  );
}
