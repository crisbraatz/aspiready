import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  linkedSignal,
  signal,
} from '@angular/core';
import { form, FormField, required, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router } from '@angular/router';

import { PRODUCT_NAME } from '../../../../core/brand/product-name';
import { ProblemCode, problemMessage } from '../../../../core/http/problem-messages';
import { LanguageCode } from '../../../../core/language/language-code';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { roleLabel } from '../../../../shared/member-role/member-role';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { InvitationAcceptance } from '../invitation-acceptance';

const maximumNameLength = 100;

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    FormField,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    SignedOutControls,
    StepProgress,
  ],
  selector: 'app-accept-invitation-page',
  templateUrl: './accept-invitation-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AcceptInvitationPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly preference = inject(LanguagePreference);

  protected readonly acceptance = inject(InvitationAcceptance);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly productName = PRODUCT_NAME.display;
  protected readonly roleText = computed(() => roleLabel(this.acceptance.organizationRole()));

  private readonly model = signal({ name: this.acceptance.name() });
  private readonly initialProblems = this.acceptance.takeNameProblems();
  private readonly serverProblems = linkedSignal<string, readonly ProblemCode[]>({
    source: () => this.model().name,
    computation: (_name, previous) => (previous === undefined ? this.initialProblems : []),
  });

  protected readonly accountForm = form(this.model, (path) => {
    required(path.name, { message: problemMessage('account.name.required') });
    validate(path.name, ({ value }) => {
      const length = value().trim().length;

      if (value() === '') {
        return undefined;
      }

      if (length === 0) {
        return { kind: 'required', message: problemMessage('account.name.required') };
      }

      return length > maximumNameLength
        ? { kind: 'maxLength', message: problemMessage('account.name.tooLong') }
        : undefined;
    });
    validate(path.name, () => {
      const code = this.serverProblems().at(0);

      return code === undefined ? undefined : { kind: 'server', message: problemMessage(code) };
    });
  });

  constructor() {
    if (this.serverProblems().length > 0) {
      this.accountForm.name().markAsTouched();
    }
  }

  protected continueToPasskey(event: Event): void {
    event.preventDefault();

    void submit(this.accountForm, async () => {
      this.acceptance.setName(this.model().name.trim());
      await this.router.navigate(['../passkey'], { relativeTo: this.route });
    });
  }

  protected switchLanguage(code: LanguageCode): void {
    this.acceptance.setName(this.model().name.trim());
    this.preference.switchLanguage(code);
  }
}
