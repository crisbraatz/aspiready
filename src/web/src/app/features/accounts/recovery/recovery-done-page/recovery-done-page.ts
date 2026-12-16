import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';

@Component({
  imports: [AccountPanel, FocusOnRender, MatButtonModule, RouterLink, SignedOutControls],
  selector: 'app-recovery-done-page',
  templateUrl: './recovery-done-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryDonePage {
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
}
