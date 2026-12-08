import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { describe, expect, it, vi } from 'vitest';

import { ProblemDetailsError } from '../../core/http/problem-details-error';
import {
  cleanOrganizationName,
  organizationNameForm,
  organizationNameProblem,
  organizationNameProblemOf,
} from './organization-name';

function problem(
  status: number,
  code: string,
  errors?: Record<string, string[]>,
): ProblemDetailsError {
  return ProblemDetailsError.fromResponse(
    new HttpErrorResponse({ status, headers: new HttpHeaders(), error: { code, errors } }),
  );
}

describe('cleanOrganizationName', () => {
  it('trims and collapses runs of whitespace to one space', () => {
    expect(cleanOrganizationName('  Acme \t  Ltd\n ')).toBe('Acme Ltd');
  });
});

describe('organizationNameProblem', () => {
  it.each(['', '   ', '\t\n'])('requires a name for %j', (value) => {
    expect(organizationNameProblem(value)).toBe('organization.name.required');
  });

  it('accepts 100 characters after cleaning and rejects 101', () => {
    expect(organizationNameProblem(`  ${'a'.repeat(100)}  `)).toBeNull();
    expect(organizationNameProblem('a'.repeat(101))).toBe('organization.name.tooLong');
  });

  it('counts the collapsed name, not the typed spaces', () => {
    expect(
      organizationNameProblem(`${'a'.repeat(50)}${' '.repeat(80)}${'b'.repeat(49)}`),
    ).toBeNull();
  });
});

describe('organizationNameProblemOf', () => {
  it('reads the problem of the name field', () => {
    expect(
      organizationNameProblemOf(
        problem(409, 'organization.name.taken', { name: ['organization.name.taken'] }),
      ),
    ).toBe('organization.name.taken');
  });

  it('reads the field regardless of its casing', () => {
    expect(
      organizationNameProblemOf(
        problem(400, 'problem.generic', { Name: ['organization.name.tooLong'] }),
      ),
    ).toBe('organization.name.tooLong');
  });

  it('reads a name code from the problem itself', () => {
    expect(organizationNameProblemOf(problem(409, 'organization.name.taken'))).toBe(
      'organization.name.taken',
    );
  });

  it('ignores other problems and other errors', () => {
    expect(organizationNameProblemOf(problem(412, 'organization.versionMismatch'))).toBeNull();
    expect(organizationNameProblemOf(new Error('boom'))).toBeNull();
  });
});

describe('organizationNameForm', () => {
  function create(initialName?: string): ReturnType<typeof organizationNameForm> {
    return TestBed.runInInjectionContext(() => organizationNameForm(initialName));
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
