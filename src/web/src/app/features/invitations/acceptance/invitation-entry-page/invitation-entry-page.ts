import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { InvitationAcceptance } from '../invitation-acceptance';
import { InvitationState } from '../invitation-state/invitation-state';

@Component({
  imports: [AccountPanel, InvitationState, SignedOutControls],
  selector: 'app-invitation-entry-page',
  templateUrl: './invitation-entry-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InvitationEntryPage implements OnInit {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly acceptance = inject(InvitationAcceptance);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  protected readonly linkState = computed(() => {
    const state = this.acceptance.state();

    return state === 'ready' ? 'loading' : state;
  });

  ngOnInit(): void {
    void this.openInvitation();
  }

  protected async openInvitation(): Promise<void> {
    if (await this.acceptance.open()) {
      await this.router.navigate([this.acceptance.existingAccount() ? 'join' : 'name'], {
        relativeTo: this.route,
        replaceUrl: true,
      });
    }
  }
}
