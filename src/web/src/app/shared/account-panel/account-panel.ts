import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { BrandLogo } from '../brand-logo/brand-logo';
import { GeneralRateLimitNotice } from '../general-rate-limit-notice/general-rate-limit-notice';

export type AccountPanelWidth = 'narrow' | 'wide' | 'table';

const panelMaximumWidths: Readonly<Record<AccountPanelWidth, string>> = {
  narrow: 'md:max-w-122',
  wide: 'md:max-w-180',
  table: 'md:max-w-240',
};

@Component({
  imports: [BrandLogo, GeneralRateLimitNotice],
  selector: 'app-account-panel',
  templateUrl: './account-panel.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block min-h-dvh' },
})
export class AccountPanel {
  readonly width = input<AccountPanelWidth>('narrow');

  protected readonly classes = computed(() => {
    const maximumWidth = panelMaximumWidths[this.width()];

    return `mx-auto flex min-h-dvh w-full max-w-118 flex-col justify-start gap-6 px-4 pt-8 pb-8 md:justify-center md:px-6 ${maximumWidth}`;
  });
}
