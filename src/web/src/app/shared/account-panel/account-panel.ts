import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type AccountPanelWidth = 'narrow' | 'wide';

@Component({
  selector: 'app-account-panel',
  templateUrl: './account-panel.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block min-h-dvh' },
})
export class AccountPanel {
  readonly width = input<AccountPanelWidth>('narrow');

  protected readonly classes = computed(() => {
    const maximumWidth = this.width() === 'wide' ? 'md:max-w-180' : 'md:max-w-122';

    return `mx-auto flex min-h-dvh w-full max-w-118 flex-col justify-start gap-6 px-4 pt-8 pb-8 md:justify-center md:px-6 ${maximumWidth}`;
  });
}
