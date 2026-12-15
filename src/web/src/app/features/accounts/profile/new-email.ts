import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, submit, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemCode, problemMessage } from '../../../core/http/problem-messages';
import { AttemptedErrorStateMatcher } from '../../../shared/totp-code/totp-code';

export const maximumEmailLength = 256;

const emailPattern = /^[^\s@]+@[^\s@]+$/u;

export interface NewEmailModel {
  email: string;
}

export interface NewEmailForm {
  readonly form: FieldTree<NewEmailModel>;
  readonly cleanEmail: Signal<string>;
  readonly model: WritableSignal<NewEmailModel>;
  readonly errorMessage: Signal<string | null>;
  readonly errorStateMatcher: ErrorStateMatcher;
  rejectWith(problem: ProblemCode): void;
  submit(action: () => Promise<void>): void;
}

export function newEmailForm(): NewEmailForm {
  const model = signal<NewEmailModel>({ email: '' });
  const attempted = signal(false);
  const rejection = linkedSignal<string, ProblemCode | null>({
    source: () => model().email,
    computation: () => null,
  });
  const emailForm = form(model, (path) => {
    validate(path.email, ({ value }) => {
      const address = value().trim();

      return emailPattern.test(address) && address.length <= maximumEmailLength
        ? undefined
        : { kind: 'format', message: problemMessage('emailChange.email.format') };
    });
    validate(path.email, () => {
      const problem = rejection();

      return problem === null ? undefined : { kind: 'server', message: problemMessage(problem) };
    });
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
    rejectWith: (problem) => {
      rejection.set(problem);
    },
    submit: (action) => {
      attempted.set(true);
      void submit(emailForm, action);
    },
  };
}
