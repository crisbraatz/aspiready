import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, submit, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemCode, problemMessage } from '../../core/http/problem-messages';

const sixDigitCodePattern = /^\d{6}$/u;

export function normalizeSixDigitCode(value: string): string {
  return value.replaceAll(' ', '');
}

export function isSixDigitCode(value: string): boolean {
  return sixDigitCodePattern.test(normalizeSixDigitCode(value));
}

export interface TotpCodeModel {
  code: string;
}

export interface TotpCodeForm {
  readonly form: FieldTree<TotpCodeModel>;
  readonly model: WritableSignal<TotpCodeModel>;
  readonly errorMessage: Signal<string | null>;
  readonly errorStateMatcher: ErrorStateMatcher;
  rejectWith(problem: ProblemCode): void;
  submit(action: () => Promise<void>): void;
  reset(): void;
}

export class AttemptedErrorStateMatcher extends ErrorStateMatcher {
  constructor(private readonly shouldShowError: () => boolean) {
    super();
  }

  override isErrorState(): boolean {
    return this.shouldShowError();
  }

  override isSignalErrorState(): boolean {
    return this.shouldShowError();
  }
}

export function totpCodeForm(formatProblem: ProblemCode = 'totp.code.format'): TotpCodeForm {
  const model = signal<TotpCodeModel>({ code: '' });
  const attempted = signal(false);
  const rejection = linkedSignal<string, ProblemCode | null>({
    source: () => model().code,
    computation: () => null,
  });
  const codeForm = form(model, (path) => {
    validate(path.code, ({ value }) =>
      isSixDigitCode(value())
        ? undefined
        : { kind: 'format', message: problemMessage(formatProblem) },
    );
    validate(path.code, () => {
      const problem = rejection();

      return problem === null ? undefined : { kind: 'server', message: problemMessage(problem) };
    });
  });

  return {
    form: codeForm,
    model,
    errorMessage: computed(() =>
      attempted() ? (codeForm.code().errors().at(0)?.message ?? null) : null,
    ),
    errorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && codeForm.code().invalid(),
    ),
    rejectWith: (problem) => {
      rejection.set(problem);
    },
    submit: (action) => {
      attempted.set(true);
      void submit(codeForm, action);
    },
    reset: () => {
      model.set({ code: '' });
      attempted.set(false);
    },
  };
}
