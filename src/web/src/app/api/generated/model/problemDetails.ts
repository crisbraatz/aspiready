import type { ProblemDetailsBlockersItem } from './problemDetailsBlockersItem';
import type { ProblemDetailsErrors } from './problemDetailsErrors';

export interface ProblemDetails {
  /** @nullable */
  type?: string | null;
  /** @nullable */
  title?: string | null;
  /**
   * @nullable
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  status?: number | string | null;
  /** @nullable */
  detail?: string | null;
  /** @nullable */
  instance?: string | null;
  /** A stable machine-readable code such as invitation.invalid. Clients translate it instead of showing the title. */
  code?: string;
  /** Field errors keyed by the field name. Each value lists the codes of that field. */
  errors?: ProblemDetailsErrors;
  /** Only with the code account.deletion.blocked: what stops the account from being deleted. */
  blockers?: ProblemDetailsBlockersItem[];
}
