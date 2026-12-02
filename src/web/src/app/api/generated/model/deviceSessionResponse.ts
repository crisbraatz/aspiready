/**
 * One active session of the signed-in account.
 */
export interface DeviceSessionResponse {
  /** The public id of the session. It is not the cookie value. */
  id: string;
  /** The browser name derived from the User-Agent when the session was created. */
  browser: string;
  /** The operating system name derived from the User-Agent when the session was created. */
  operatingSystem: string;
  /** When the session was created. */
  createdAt: string;
  /** When the session was last used, at a granularity of five minutes. */
  lastUsedAt: string;
  /** `true` for the session that made this request. */
  isCurrent: boolean;
}
