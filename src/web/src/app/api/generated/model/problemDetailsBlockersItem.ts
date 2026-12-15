export type ProblemDetailsBlockersItem = {
  /** Either platformAdministrator or organizationAdministrator. */
  kind?: string;
  /** @nullable */
  organizationId?: string | null;
  /** @nullable */
  organizationName?: string | null;
  /**
   * Either needsConfiguration, active or suspended.
   * @nullable
   */
  organizationStatus?: string | null;
};
