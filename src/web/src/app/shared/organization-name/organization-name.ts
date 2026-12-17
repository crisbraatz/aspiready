import { ProblemCode } from '../../core/http/problem-messages';
import { NameForm, nameForm, NameProblemCodes, nameProblemOf } from '../name-form/name-form';

export const maximumOrganizationNameLength = 100;

const problemCodes: NameProblemCodes = {
  required: 'organization.name.required',
  tooLong: 'organization.name.tooLong',
  invalid: 'organization.name.invalid',
};

const serverProblemCodes: readonly ProblemCode[] = [
  problemCodes.required,
  problemCodes.tooLong,
  'organization.name.invalid',
  'organization.name.taken',
];

export function organizationNameProblemOf(error: unknown): ProblemCode | null {
  return nameProblemOf(error, serverProblemCodes);
}

export function organizationNameForm(initialName = ''): NameForm {
  return nameForm({
    initialName,
    codes: problemCodes,
    maximumLength: maximumOrganizationNameLength,
  });
}
