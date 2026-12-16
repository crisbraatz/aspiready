import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { NoteResponse, NoteSummaryResponse } from '../../api/generated/model';
import { NotesService } from '../../api/generated/notes/notes.service';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../core/http/failure-outcome';
import { problemOf } from '../../core/http/problem-code-of';
import { ProblemDetailsError } from '../../core/http/problem-details-error';
import { ProblemCode } from '../../core/http/problem-messages';
import { versionHeader } from '../organizations/organizations';

export const notesPageSize = 20;
export const maximumNoteTitleLength = 120;
export const maximumNoteBodyLength = 4000;
export const maximumNoteSearchLength = 120;

export interface NotesList {
  readonly items: readonly NoteSummaryResponse[];
  readonly page: number;
  readonly total: number;
}

export interface NoteFieldProblems {
  readonly title: ProblemCode | null;
  readonly body: ProblemCode | null;
}

export interface AccessFailureOutcome {
  readonly kind: 'lostAccess' | 'noteGone' | 'unavailable';
}

export type NoteLoadFailure = AccessFailureOutcome['kind'] | 'failed';

export type NoteLoad<T> =
  { readonly kind: 'loaded'; readonly value: T } | { readonly kind: NoteLoadFailure };

export type NoteSaveOutcome =
  | { readonly kind: 'saved'; readonly note: NoteResponse }
  | { readonly kind: 'fieldsRejected'; readonly problems: NoteFieldProblems }
  | { readonly kind: 'versionMismatch' }
  | AccessFailureOutcome
  | RateLimitedOutcome
  | FailedOutcome;

export type NoteDeleteOutcome =
  { readonly kind: 'deleted' } | AccessFailureOutcome | RateLimitedOutcome | FailedOutcome;

@Injectable({ providedIn: 'root' })
export class Notes {
  private readonly api = inject(NotesService);

  async list(organizationId: string, search: string, page: number): Promise<NoteLoad<NotesList>> {
    try {
      const response = await firstValueFrom(
        this.api.listNotes(organizationId, {
          page,
          ...(search === '' ? {} : { search }),
        }),
      );

      return {
        kind: 'loaded',
        value: {
          items: response.items,
          page: Number(response.page),
          total: Number(response.total),
        },
      };
    } catch (error) {
      return loadFailureOf(error);
    }
  }

  async detail(organizationId: string, noteId: string): Promise<NoteLoad<NoteResponse>> {
    try {
      return {
        kind: 'loaded',
        value: await firstValueFrom(this.api.getNote(organizationId, noteId)),
      };
    } catch (error) {
      return loadFailureOf(error);
    }
  }

  async create(organizationId: string, title: string, body: string): Promise<NoteSaveOutcome> {
    try {
      const note = await firstValueFrom(this.api.createNote(organizationId, { title, body }));

      return { kind: 'saved', note };
    } catch (error) {
      return saveFailureOf(error);
    }
  }

  async edit(
    organizationId: string,
    noteId: string,
    title: string,
    body: string,
    version: number | string,
  ): Promise<NoteSaveOutcome> {
    try {
      const note = await firstValueFrom(
        this.api.editNote(
          organizationId,
          noteId,
          { title, body },
          { headers: versionHeader(version) },
        ),
      );

      return { kind: 'saved', note };
    } catch (error) {
      return saveFailureOf(error);
    }
  }

  async remove(organizationId: string, noteId: string): Promise<NoteDeleteOutcome> {
    try {
      await firstValueFrom(this.api.deleteNote(organizationId, noteId));

      return { kind: 'deleted' };
    } catch (error) {
      return accessOrFailureOf(error);
    }
  }
}

function loadFailureOf(error: unknown): { readonly kind: NoteLoadFailure } {
  const outcome = accessOrFailureOf(error);

  return { kind: outcome.kind === 'rateLimited' ? 'failed' : outcome.kind };
}

function saveFailureOf(error: unknown): NoteSaveOutcome {
  if (problemOf(error)?.code === 'note.versionMismatch') {
    return { kind: 'versionMismatch' };
  }

  const problems = fieldProblemsOf(error);

  return problems === null ? accessOrFailureOf(error) : { kind: 'fieldsRejected', problems };
}

function accessOrFailureOf(
  error: unknown,
): AccessFailureOutcome | RateLimitedOutcome | FailedOutcome {
  switch (problemOf(error)?.code) {
    case 'organization.notFound':
      return { kind: 'lostAccess' };
    case 'note.notFound':
      return { kind: 'noteGone' };
    case 'organization.unavailable':
      return { kind: 'unavailable' };
    default:
      return failureOutcomeOf(error);
  }
}

function fieldProblemsOf(error: unknown): NoteFieldProblems | null {
  if (!(error instanceof ProblemDetailsError)) {
    return null;
  }

  const codes = [error.code, ...Object.values(error.fieldErrors).flat()];
  const title = codes.find((code) => code.startsWith('note.title.')) ?? null;
  const body = codes.find((code) => code.startsWith('note.body.')) ?? null;

  return title === null && body === null ? null : { title, body };
}
