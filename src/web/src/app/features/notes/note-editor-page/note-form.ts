import { computed, linkedSignal, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form, submit, validate } from '@angular/forms/signals';
import { ErrorStateMatcher } from '@angular/material/core';

import { ProblemCode, problemMessage } from '../../../core/http/problem-messages';
import { AttemptedErrorStateMatcher } from '../../../shared/totp-code/totp-code';
import { maximumNoteBodyLength, maximumNoteTitleLength, NoteFieldProblems } from '../notes';

export interface NoteModel {
  title: string;
  body: string;
}

export interface NoteForm {
  readonly form: FieldTree<NoteModel>;
  readonly model: WritableSignal<NoteModel>;
  readonly cleanTitle: Signal<string>;
  readonly titleError: Signal<string | null>;
  readonly bodyError: Signal<string | null>;
  readonly titleErrorStateMatcher: ErrorStateMatcher;
  readonly bodyErrorStateMatcher: ErrorStateMatcher;
  rejectWith(problems: NoteFieldProblems): void;
  submit(action: () => Promise<void>): Promise<void>;
  focusFirstError(): void;
  reset(note: NoteModel): void;
}

export function cleanTitle(value: string): string {
  return value.trim();
}

function cleanBody(value: string): string {
  return value.replaceAll(/\r\n?/gu, '\n').trimEnd();
}

export function titleProblem(value: string): ProblemCode | null {
  const title = cleanTitle(value);

  if (title === '') {
    return 'note.title.required';
  }

  return title.length > maximumNoteTitleLength ? 'note.title.tooLong' : null;
}

export function bodyProblem(value: string): ProblemCode | null {
  return cleanBody(value).length > maximumNoteBodyLength ? 'note.body.tooLong' : null;
}

function problemError(kind: string, problem: ProblemCode | null) {
  return problem === null ? undefined : { kind, message: problemMessage(problem) };
}

export function noteForm(initial: NoteModel): NoteForm {
  const model = signal<NoteModel>(initial);
  const attempted = signal(false);
  const titleRejection = linkedSignal<string, ProblemCode | null>({
    source: () => model().title,
    computation: () => null,
  });
  const bodyRejection = linkedSignal<string, ProblemCode | null>({
    source: () => model().body,
    computation: () => null,
  });
  const noteFields = form(model, (path) => {
    validate(path.title, ({ value }) => problemError('title', titleProblem(value())));
    validate(path.title, () => problemError('server', titleRejection()));
    validate(path.body, ({ value }) => problemError('body', bodyProblem(value())));
    validate(path.body, () => problemError('server', bodyRejection()));
  });

  return {
    form: noteFields,
    model,
    cleanTitle: computed(() => cleanTitle(model().title)),
    titleError: computed(() =>
      attempted() ? (noteFields.title().errors().at(0)?.message ?? null) : null,
    ),
    bodyError: computed(() =>
      attempted() ? (noteFields.body().errors().at(0)?.message ?? null) : null,
    ),
    titleErrorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && noteFields.title().invalid(),
    ),
    bodyErrorStateMatcher: new AttemptedErrorStateMatcher(
      () => attempted() && noteFields.body().invalid(),
    ),
    rejectWith: (problems) => {
      titleRejection.set(problems.title);
      bodyRejection.set(problems.body);
    },
    submit: async (action) => {
      attempted.set(true);
      await submit(noteFields, action);
    },
    focusFirstError: () => {
      const invalid = [noteFields.title, noteFields.body].find((field) => field().invalid());

      invalid?.().focusBoundControl();
    },
    reset: (note) => {
      model.set(note);
      attempted.set(false);
    },
  };
}
