import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, submit, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemDetailsError } from '../../core/http/problem-details-error';
import { ProblemCode, problemMessage } from '../../core/http/problem-messages';
import { AttemptedErrorStateMatcher } from '../totp-code/totp-code';

export const maximumOrganizationNameLength = 100;

const nameProblemCodes: readonly ProblemCode[] = [
  'organization.name.required',
  'organization.name.tooLong',
  'organization.name.taken',
];

export function cleanOrganizationName(value: string): string {
  return value.trim().replaceAll(/\s+/gu, ' ');
}

export function organizationNameProblem(value: string): ProblemCode | null {
  const clean = cleanOrganizationName(value);

  if (clean === '') {
    return 'organization.name.required';
  }

  return clean.length > maximumOrganizationNameLength ? 'organization.name.tooLong' : null;
}

export function organizationNameProblemOf(error: unknown): ProblemCode | null {
  if (!(error instanceof ProblemDetailsError)) {
    return null;
  }

  const fieldProblems = Object.entries(error.fieldErrors)
    .filter(([field]) => field.toLowerCase() === 'name')
    .flatMap(([, codes]) => codes);

  return [...fieldProblems, error.code].find((code) => nameProblemCodes.includes(code)) ?? null;
}

export interface OrganizationNameModel {
  name: string;
}

export interface OrganizationNameForm {
  readonly form: FieldTree<OrganizationNameModel>;
  readonly model: WritableSignal<OrganizationNameModel>;
  readonly cleanName: Signal<string>;
  readonly errorMessage: Signal<string | null>;
  readonly errorStateMatcher: ErrorStateMatcher;
  rejectWith(problem: ProblemCode): void;
  submit(action: () => Promise<void>): void;
  reset(name: string): void;
}

export function organizationNameForm(initialName = ''): OrganizationNameForm {
  const model = signal<OrganizationNameModel>({ name: initialName });
  const attempted = signal(false);
  const rejection = linkedSignal<string, ProblemCode | null>({
    source: () => model().name,
    computation: () => null,
  });
  const nameForm = form(model, (path) => {
    validate(path.name, ({ value }) => {
      const problem = organizationNameProblem(value());

      return problem === null ? undefined : { kind: 'name', message: problemMessage(problem) };
    });
    validate(path.name, () => {
      const problem = rejection();

      return problem === null ? undefined : { kind: 'server', message: problemMessage(problem) };
    });
  });

  return {
    form: nameForm,
    model,
    cleanName: computed(() => cleanOrganizationName(model().name)),
    errorMessage: computed(() =>
      attempted() ? (nameForm.name().errors().at(0)?.message ?? null) : null,
    ),
    errorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && nameForm.name().invalid(),
    ),
    rejectWith: (problem) => {
      rejection.set(problem);
    },
    submit: (action) => {
      attempted.set(true);
      void submit(nameForm, action);
    },
    reset: (name) => {
      model.set({ name });
      attempted.set(false);
    },
  };
}
