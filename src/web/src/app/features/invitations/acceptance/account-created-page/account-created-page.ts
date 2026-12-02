import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { InvitationAcceptance } from '../invitation-acceptance';

@Component({
  imports: [AccountPanel, FocusOnRender, LanguageSelector, MatButtonModule, RouterLink],
  selector: 'app-account-created-page',
  templateUrl: './account-created-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountCreatedPage {
  protected readonly account = inject(InvitationAcceptance).createdAccount;
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
}
