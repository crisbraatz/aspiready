import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { problemMessage } from '../../../core/http/problem-messages';
import { AttemptedErrorStateMatcher } from '../../../shared/totp-code/totp-code';

const emailPattern = /^[^\s@]+@[^\s@]+$/u;
const maximumEmailLength = 256;

export function responsibleEmailProblemOf(error: unknown): boolean {
  return (
    error instanceof ProblemDetailsError &&
    (error.code === 'invitation.email.format' ||
      Object.values(error.fieldErrors).some((codes) => codes.includes('invitation.email.format')))
  );
}

export interface ResponsibleEmailModel {
  email: string;
}

export interface ResponsibleEmailForm {
  readonly form: FieldTree<ResponsibleEmailModel>;
  readonly model: WritableSignal<ResponsibleEmailModel>;
  readonly cleanEmail: Signal<string>;
  readonly errorMessage: Signal<string | null>;
  readonly errorStateMatcher: ErrorStateMatcher;
  attempt(): boolean;
  reject(): void;
}

export function responsibleEmailForm(initialEmail = ''): ResponsibleEmailForm {
  const model = signal<ResponsibleEmailModel>({ email: initialEmail });
  const attempted = signal(false);
  const rejected = linkedSignal<string, boolean>({
    source: () => model().email,
    computation: () => false,
  });
  const emailForm = form(model, (path) => {
    validate(path.email, ({ value }) => {
      const address = value().trim();

      return emailPattern.test(address) && address.length <= maximumEmailLength
        ? undefined
        : { kind: 'format', message: problemMessage('invitation.email.format') };
    });
    validate(path.email, () =>
      rejected()
        ? { kind: 'server', message: problemMessage('invitation.email.format') }
        : undefined,
    );
  });

  return {
    form: emailForm,
    model,
    cleanEmail: computed(() => model().email.trim()),
    errorMessage: computed(() =>
      attempted() ? (emailForm.email().errors().at(0)?.message ?? null) : null,
    ),
    errorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && emailForm.email().invalid(),
    ),
    attempt: () => {
      attempted.set(true);

      return emailForm.email().valid();
    },
    reject: () => {
      rejected.set(true);
    },
  };
}
