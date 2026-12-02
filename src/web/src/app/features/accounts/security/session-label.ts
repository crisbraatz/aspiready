import { DeviceSessionResponse } from '../../../api/generated/model';

const unknownReportedByTheApi = 'Unknown';

export function describeSession(
  session: Pick<DeviceSessionResponse, 'browser' | 'operatingSystem'>,
): string {
  const browser = isKnown(session.browser) ? session.browser : null;
  const operatingSystem = isKnown(session.operatingSystem) ? session.operatingSystem : null;

  if (browser !== null && operatingSystem !== null) {
    return $localize`:@@security.sessions.device:${browser}:browser: on ${operatingSystem}:operatingSystem:`;
  }

  if (browser !== null) {
    return browser;
  }

  if (operatingSystem !== null) {
    return $localize`:@@security.sessions.unknownBrowser:Unknown browser on ${operatingSystem}:operatingSystem:`;
  }

  return $localize`:@@security.sessions.unknownDevice:Unknown device`;
}

function isKnown(value: string): boolean {
  return value.trim() !== '' && value !== unknownReportedByTheApi;
}
