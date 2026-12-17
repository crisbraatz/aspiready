import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, submit, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemDetailsError } from '../../core/http/problem-details-error';
import { ProblemCode, problemMessage } from '../../core/http/problem-messages';
import { AttemptedErrorStateMatcher } from '../totp-code/totp-code';

export interface NameProblemCodes {
  readonly required: ProblemCode;
  readonly tooLong: ProblemCode;
  readonly invalid?: ProblemCode;
}

export interface NameFormOptions {
  readonly initialName: string;
  readonly codes: NameProblemCodes;
  readonly maximumLength: number;
}

export interface NameModel {
  name: string;
}

export interface NameForm {
  readonly form: FieldTree<NameModel>;
  readonly model: WritableSignal<NameModel>;
  readonly cleanName: Signal<string>;
  readonly errorMessage: Signal<string | null>;
  readonly errorStateMatcher: ErrorStateMatcher;
  rejectWith(problem: ProblemCode): void;
  submit(action: () => Promise<void>): void;
  reset(name: string): void;
}

const forbiddenNameCharacters = /[\p{Cc}\u061C\u200E\u200F\u202A-\u202E\u2066-\u2069]/u;

export function cleanName(value: string): string {
  return value.trim().replaceAll(/\s+/gu, ' ');
}

export function hasForbiddenNameCharacter(value: string): boolean {
  return forbiddenNameCharacters.test(value);
}

export function nameProblem(
  value: string,
  codes: NameProblemCodes,
  maximumLength: number,
): ProblemCode | null {
  const clean = cleanName(value);

  if (clean === '') {
    return codes.required;
  }

  if (clean.length > maximumLength) {
    return codes.tooLong;
  }

  if (codes.invalid !== undefined && hasForbiddenNameCharacter(value)) {
    return codes.invalid;
  }

  return null;
}

export function nameProblemOf(error: unknown, codes: readonly ProblemCode[]): ProblemCode | null {
  if (!(error instanceof ProblemDetailsError)) {
    return null;
  }

  const fieldProblems = Object.entries(error.fieldErrors)
    .filter(([field]) => field.toLowerCase() === 'name')
    .flatMap(([, fieldCodes]) => fieldCodes);

  return [...fieldProblems, error.code].find((code) => codes.includes(code)) ?? null;
}

export function nameForm(options: NameFormOptions): NameForm {
  const model = signal<NameModel>({ name: options.initialName });
  const attempted = signal(false);
  const rejection = linkedSignal<string, ProblemCode | null>({
    source: () => model().name,
    computation: () => null,
  });
  const nameField = form(model, (path) => {
    validate(path.name, ({ value }) => {
      const problem = nameProblem(value(), options.codes, options.maximumLength);

      return problem === null ? undefined : { kind: 'name', message: problemMessage(problem) };
    });
    validate(path.name, () => {
      const problem = rejection();

      return problem === null ? undefined : { kind: 'server', message: problemMessage(problem) };
    });
  });

  return {
    form: nameField,
    model,
    cleanName: computed(() => cleanName(model().name)),
    errorMessage: computed(() =>
      attempted() ? (nameField.name().errors().at(0)?.message ?? null) : null,
    ),
    errorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && nameField.name().invalid(),
    ),
    rejectWith: (problem) => {
      rejection.set(problem);
    },
    submit: (action) => {
      attempted.set(true);
      void submit(nameField, action);
    },
    reset: (name) => {
      model.set({ name });
      attempted.set(false);
    },
  };
}
