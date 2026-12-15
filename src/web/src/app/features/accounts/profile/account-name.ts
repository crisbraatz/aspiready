import { ProblemCode } from '../../../core/http/problem-messages';
import {
  NameForm,
  nameForm,
  NameProblemCodes,
  nameProblemOf,
} from '../../../shared/name-form/name-form';

export const maximumAccountNameLength = 100;

const problemCodes: NameProblemCodes = {
  required: 'account.name.required',
  tooLong: 'account.name.tooLong',
};

const serverProblemCodes: readonly ProblemCode[] = [problemCodes.required, problemCodes.tooLong];

export function accountNameProblemOf(error: unknown): ProblemCode | null {
  return nameProblemOf(error, serverProblemCodes);
}

export function accountNameForm(initialName = ''): NameForm {
  return nameForm({
    initialName,
    codes: problemCodes,
    maximumLength: maximumAccountNameLength,
  });
}
