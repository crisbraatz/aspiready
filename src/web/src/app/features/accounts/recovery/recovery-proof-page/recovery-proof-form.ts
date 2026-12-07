import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, submit, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemCode, problemMessage } from '../../../../core/http/problem-messages';
import { AttemptedErrorStateMatcher, isSixDigitCode } from '../../../../shared/totp-code/totp-code';

const recoveryKeyPattern = /^[0-9A-HJKMNP-TV-Z]{32}$/u;

export function normalizeRecoveryKey(value: string): string {
  return value.replaceAll(/[\s-]/gu, '').toUpperCase();
}

export function isRecoveryKey(value: string): boolean {
  return recoveryKeyPattern.test(normalizeRecoveryKey(value));
}

export interface RecoveryProofModel {
  code: string;
  recoveryKey: string;
}

export type RecoveryProofField = keyof RecoveryProofModel;

export interface RecoveryProofForm {
  readonly form: FieldTree<RecoveryProofModel>;
  readonly model: WritableSignal<RecoveryProofModel>;
  readonly codeError: Signal<string | null>;
  readonly keyError: Signal<string | null>;
  readonly codeErrorStateMatcher: ErrorStateMatcher;
  readonly keyErrorStateMatcher: ErrorStateMatcher;
  rejectWith(field: RecoveryProofField, problem: ProblemCode): void;
  submit(action: () => Promise<void>): void;
}

export function recoveryProofForm(): RecoveryProofForm {
  const model = signal<RecoveryProofModel>({ code: '', recoveryKey: '' });
  const attempted = signal(false);
  const codeRejection = rejectionOf(() => model().code);
  const keyRejection = rejectionOf(() => model().recoveryKey);

  const proofForm = form(model, (path) => {
    validate(path.code, ({ value }) =>
      isSixDigitCode(value())
        ? undefined
        : { kind: 'format', message: problemMessage('recovery.code.format') },
    );
    validate(path.code, () => serverProblemOf(codeRejection()));
    validate(path.recoveryKey, ({ value }) =>
      isRecoveryKey(value())
        ? undefined
        : { kind: 'format', message: problemMessage('recovery.key.format') },
    );
    validate(path.recoveryKey, () => serverProblemOf(keyRejection()));
  });

  return {
    form: proofForm,
    model,
    codeError: computed(() =>
      attempted() ? (proofForm.code().errors().at(0)?.message ?? null) : null,
    ),
    keyError: computed(() =>
      attempted() ? (proofForm.recoveryKey().errors().at(0)?.message ?? null) : null,
    ),
    codeErrorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && proofForm.code().invalid(),
    ),
    keyErrorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && proofForm.recoveryKey().invalid(),
    ),
    rejectWith: (field, problem) => {
      (field === 'code' ? codeRejection : keyRejection).set(problem);
    },
    submit: (action) => {
      attempted.set(true);
      void submit(proofForm, action);
    },
  };
}

function rejectionOf(source: () => string): WritableSignal<ProblemCode | null> {
  return linkedSignal<string, ProblemCode | null>({ source, computation: () => null });
}

function serverProblemOf(
  problem: ProblemCode | null,
): { kind: string; message: string } | undefined {
  return problem === null ? undefined : { kind: 'server', message: problemMessage(problem) };
}
