import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { SupportContacts } from '../../../../shared/support-contacts/support-contacts';
import {
  SupportContactsLoader,
  SupportOutcome,
} from '../../../../shared/support-contacts/support-contacts-loader';
import { Recovery } from '../recovery';

type SupportStep = 'loading' | SupportOutcome;

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    MatButtonModule,
    MatProgressBarModule,
    RouterLink,
    SignedOutControls,
    SupportContacts,
  ],
  selector: 'app-recovery-support-page',
  templateUrl: './recovery-support-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoverySupportPage implements OnInit {
  private readonly recovery = inject(Recovery);
  private readonly loader = inject(SupportContactsLoader);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly contacts = this.loader.contacts;
  protected readonly step = signal<SupportStep>('loading');
  protected readonly notice = this.noticeMessage();

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.step.set('loading');
    this.step.set(await this.loader.load());
  }

  protected failureMessage(): string {
    return problemMessage(this.loader.problemCode());
  }

  private noticeMessage(): string | null {
    return this.recovery.takeNotice() === 'attemptsExhausted'
      ? problemMessage('recovery.attemptsExhausted')
      : null;
  }
}
