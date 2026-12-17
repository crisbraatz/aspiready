import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { describe, expect, it } from 'vitest';

import { ProblemDetailsError } from '../../core/http/problem-details-error';
import { organizationNameForm, organizationNameProblemOf } from './organization-name';

function problem(
  status: number,
  code: string,
  errors?: Record<string, string[]>,
): ProblemDetailsError {
  return ProblemDetailsError.fromResponse(
    new HttpErrorResponse({ status, headers: new HttpHeaders(), error: { code, errors } }),
  );
}

describe('organizationNameProblemOf', () => {
  it('reads the taken problem of the name field', () => {
    expect(
      organizationNameProblemOf(
        problem(409, 'organization.name.taken', { name: ['organization.name.taken'] }),
      ),
    ).toBe('organization.name.taken');
  });

  it('reads the invalid problem of the name field', () => {
    expect(
      organizationNameProblemOf(
        problem(400, 'problem.validation', { name: ['organization.name.invalid'] }),
      ),
    ).toBe('organization.name.invalid');
  });

  it('ignores other problems', () => {
    expect(organizationNameProblemOf(problem(412, 'organization.versionMismatch'))).toBeNull();
  });
});

describe('organizationNameForm', () => {
  it('requires a name with the organization message', async () => {
    const name = TestBed.runInInjectionContext(() => organizationNameForm());

    name.submit(() => Promise.resolve());
    await Promise.resolve();

    expect(name.errorMessage()).toBe("Enter the organization's name.");
  });

  it('rejects control and bidirectional characters with the organization message', async () => {
    const name = TestBed.runInInjectionContext(() => organizationNameForm('Acme\u202ELtd'));

    name.submit(() => Promise.resolve());
    await Promise.resolve();

    expect(name.errorMessage()).toBe('Remove the control or hidden characters from the name.');
  });
});
