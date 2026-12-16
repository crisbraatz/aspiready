import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatBottomSheet, MatBottomSheetConfig } from '@angular/material/bottom-sheet';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { LanguagePreference } from '../../../core/language/language-preference';
import { LanguageSelector } from '../../../core/language/language-selector';
import { LocalizationSettings } from '../../../core/language/localization-settings';
import { SkipLink } from '../../../core/layout/skip-link/skip-link';
import { AppearanceToggle } from '../../../shared/appearance-toggle/appearance-toggle';
import { BrandLogo } from '../../../shared/brand-logo/brand-logo';
import { Icon } from '../../../shared/icon/icon';
import { LandingMenuSheet } from '../landing-menu-sheet/landing-menu-sheet';
import { ReadyPeak } from '../ready-peak/ready-peak';

@Component({
  imports: [
    AppearanceToggle,
    BrandLogo,
    Icon,
    LanguageSelector,
    MatButtonModule,
    ReadyPeak,
    RouterLink,
    SkipLink,
  ],
  selector: 'app-landing-page',
  templateUrl: './landing-page.html',
  styleUrl: './landing-page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class LandingPage {
  private readonly bottomSheet = inject(MatBottomSheet);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  protected openMenu(): void {
    this.bottomSheet.open(
      LandingMenuSheet,
      Object.assign(new MatBottomSheetConfig(), {
        ariaLabel: $localize`:@@landing.menu.label:Menu`,
      }),
    );
  }
}
