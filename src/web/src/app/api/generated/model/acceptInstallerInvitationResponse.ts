/**
 * The result of accepting the installer invitation.
 */
export interface AcceptInstallerInvitationResponse {
  /** The recovery key in groups of four characters. It is shown once and only its hash is stored. */
  recoveryKey: string;
}
