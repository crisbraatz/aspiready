import { ProblemCode } from '../../../core/http/problem-messages';

export function isExpiredGrant(code: ProblemCode): boolean {
  return code === 'grant.invalid' || code === 'grant.required';
}
