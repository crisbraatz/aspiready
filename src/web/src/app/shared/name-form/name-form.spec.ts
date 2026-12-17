import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { describe, expect, it, vi } from 'vitest';

import { ProblemDetailsError } from '../../core/http/problem-details-error';
import {
  cleanName,
  hasForbiddenNameCharacter,
  nameForm,
  NameForm,
  nameProblem,
  nameProblemOf,
} from './name-form';

const codes = {
  required: 'organization.name.required',
  tooLong: 'organization.name.tooLong',
  invalid: 'organization.name.invalid',
} as const;

function problem(
  status: number,
  code: string,
  errors?: Record<string, string[]>,
): ProblemDetailsError {
  return ProblemDetailsError.fromResponse(
    new HttpErrorResponse({ status, headers: new HttpHeaders(), error: { code, errors } }),
  );
}

describe('cleanName', () => {
  it('trims and collapses runs of whitespace to one space', () => {
    expect(cleanName('  Acme \t  Ltd\n ')).toBe('Acme Ltd');
  });
});

describe('nameProblem', () => {
  it.each(['', '   ', '\t\n'])('requires a name for %j', (value) => {
    expect(nameProblem(value, codes, 100)).toBe(codes.required);
  });

  it('accepts the maximum length after cleaning and rejects one more', () => {
    expect(nameProblem(`  ${'a'.repeat(100)}  `, codes, 100)).toBeNull();
    expect(nameProblem('a'.repeat(101), codes, 100)).toBe(codes.tooLong);
  });

  it('counts the collapsed name, not the typed spaces', () => {
    expect(
      nameProblem(`${'a'.repeat(50)}${' '.repeat(80)}${'b'.repeat(49)}`, codes, 100),
    ).toBeNull();
  });

  it.each([
    'Acme\u0000Ltd',
    'Acme\tLtd',
    'Acme\nLtd',
    'Acme\rLtd',
    'Acme\u001BLtd',
    'Acme\u007FLtd',
    'Acme\u0085Ltd',
    'Acme\u061CLtd',
    'Acme\u200ELtd',
    'Acme\u200FLtd',
    'Acme\u202ELtd',
    'Acme\u2066Ltd',
    '\u202E',
  ])(
    'rejects control and bidirectional characters for %j when an invalid code is configured',
    (value) => {
      expect(hasForbiddenNameCharacter(value)).toBe(true);
      expect(nameProblem(value, codes, 100)).toBe(codes.invalid);
    },
  );

  it('skips the invalid check when no invalid code is configured', () => {
    const accountCodes = {
      required: 'account.name.required',
      tooLong: 'account.name.tooLong',
    } as const;

    expect(nameProblem('Acme\u202ELtd', accountCodes, 100)).toBeNull();
  });
});

describe('nameProblemOf', () => {
  const accepted = [codes.required, codes.tooLong, 'organization.name.taken'] as const;

  it('reads the problem of the name field', () => {
    expect(
      nameProblemOf(
        problem(409, 'organization.name.taken', { name: ['organization.name.taken'] }),
        accepted,
      ),
    ).toBe('organization.name.taken');
  });

  it('reads the field regardless of its casing', () => {
    expect(
      nameProblemOf(problem(400, 'problem.generic', { Name: [codes.tooLong] }), accepted),
    ).toBe(codes.tooLong);
  });

  it('reads a name code from the problem itself', () => {
    expect(nameProblemOf(problem(409, 'organization.name.taken'), accepted)).toBe(
      'organization.name.taken',
    );
  });

  it('ignores codes that are not accepted, other problems and other errors', () => {
    expect(nameProblemOf(problem(409, 'organization.name.taken'), [codes.required])).toBeNull();
    expect(nameProblemOf(problem(412, 'organization.versionMismatch'), accepted)).toBeNull();
    expect(nameProblemOf(new Error('boom'), accepted)).toBeNull();
  });
});

describe('nameForm', () => {
  function create(initialName = ''): NameForm {
    return TestBed.runInInjectionContext(() =>
      nameForm({ initialName, codes, maximumLength: 100 }),
    );
  }

  it('shows nothing before a submit was tried', () => {
    const name = create();

    expect(name.errorMessage()).toBeNull();
  });

  it('reports a missing name after a submit and does not run the action', async () => {
    const name = create();
    const action = vi.fn<() => Promise<void>>();

    name.submit(action);
    await Promise.resolve();

    expect(name.errorMessage()).toBe("Enter the organization's name.");
    expect(action).not.toHaveBeenCalled();
  });

  it('runs the action for a valid name and exposes the cleaned name', async () => {
    const name = create('  Acme   Ltd ');
    const action = vi.fn<() => Promise<void>>().mockResolvedValue();

    name.submit(action);
    await Promise.resolve();

    expect(action).toHaveBeenCalledOnce();
    expect(name.cleanName()).toBe('Acme Ltd');
  });

  it('shows the server rejection until the name changes', async () => {
    const name = create('Acme');
    name.submit(() => Promise.resolve());
    await Promise.resolve();

    name.rejectWith('organization.name.taken');

    expect(name.errorMessage()).toBe('That name is already in use. Choose another one.');
    name.model.set({ name: 'Acme 2' });
    expect(name.errorMessage()).toBeNull();
  });

  it('starts over with a new name and no error', async () => {
    const name = create();
    name.submit(() => Promise.resolve());
    await Promise.resolve();

    name.reset('Beta');

    expect(name.model().name).toBe('Beta');
    expect(name.errorMessage()).toBeNull();
  });
});
