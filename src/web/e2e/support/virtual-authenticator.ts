import { type Browser, type BrowserContext, type Page, test as base } from '@playwright/test';

export interface Device {
  readonly context: BrowserContext;
  readonly page: Page;
  approve(): Promise<void>;
}

export interface SecondDeviceOptions {
  readonly approved?: boolean;
  readonly signedIn?: boolean;
  readonly from?: Device;
}

export interface VirtualAuthenticator {
  approve(): Promise<void>;
  cancel(): Promise<void>;
  openSecondDevice(options?: SecondDeviceOptions): Promise<Device>;
  openNewPersonDevice(): Promise<Device>;
  takeOverCounters(device: Device): Promise<void>;
  refuseAssertions(): Promise<() => Promise<void>>;
}

interface DeviceOptions {
  readonly browser: Browser;
  readonly context: BrowserContext;
  readonly baseURL: string | undefined;
  readonly locale: string | undefined;
  readonly colorScheme: 'light' | 'dark' | 'no-preference' | null | undefined;
  readonly viewport: { width: number; height: number } | null;
}

async function addCancellingAuthenticator(context: BrowserContext, page: Page): Promise<void> {
  const client = await context.newCDPSession(page);
  await client.send('WebAuthn.enable');
  await client.send('WebAuthn.addVirtualAuthenticator', {
    options: {
      protocol: 'ctap2',
      ctap2Version: 'ctap2_1',
      transport: 'internal',
      hasResidentKey: true,
      hasUserVerification: true,
      isUserVerified: false,
      automaticPresenceSimulation: true,
    },
  });
}

async function openSecondDevice(
  options: DeviceOptions,
  secondDevice: SecondDeviceOptions,
): Promise<Device> {
  const approved = secondDevice.approved !== false;
  const source = secondDevice.from?.context ?? options.context;
  const storageState = await source.storageState({ credentials: approved });
  const context = await options.browser.newContext({
    storageState,
    baseURL: options.baseURL,
    locale: options.locale,
    colorScheme: options.colorScheme,
    viewport: options.viewport,
  });

  const page = await context.newPage();

  if (secondDevice.signedIn !== true) {
    await context.clearCookies();
  }

  if (approved) {
    await context.credentials.install();
  } else {
    await addCancellingAuthenticator(context, page);
  }

  return {
    context,
    page,
    approve: async (): Promise<void> => {
      const rpId = new URL(options.baseURL ?? 'https://localhost').hostname;

      for (const credential of await source.credentials.get({ rpId })) {
        await context.credentials.create(rpId, credential);
      }

      await context.credentials.install();
    },
  };
}

export const test = base.extend<{ virtualAuthenticator: VirtualAuthenticator }>({
  virtualAuthenticator: async (
    { browser, context, page, baseURL, locale, colorScheme, viewport },
    use,
  ) => {
    const devices: Device[] = [];

    await use({
      openSecondDevice: async (secondDevice = {}): Promise<Device> => {
        const device = await openSecondDevice(
          { browser, context, baseURL, locale, colorScheme, viewport },
          secondDevice,
        );

        devices.push(device);

        return device;
      },
      openNewPersonDevice: async (): Promise<Device> => {
        const created = await browser.newContext({ baseURL, locale, colorScheme, viewport });
        const page = await created.newPage();

        await created.credentials.install();

        const device: Device = {
          context: created,
          page,
          approve: async (): Promise<void> => {
            await created.credentials.install();
          },
        };

        devices.push(device);

        return device;
      },
      refuseAssertions: async (): Promise<() => Promise<void>> => {
        await page.evaluate(() => {
          const holder = window as Window & {
            originalCredentialsGet?: CredentialsContainer['get'];
          };
          holder.originalCredentialsGet = navigator.credentials.get.bind(navigator.credentials);
          navigator.credentials.get = (): Promise<Credential | null> =>
            Promise.reject(new DOMException('The operation was cancelled.', 'NotAllowedError'));
        });

        return async (): Promise<void> => {
          await page.evaluate(() => {
            const holder = window as Window & {
              originalCredentialsGet?: CredentialsContainer['get'];
            };

            if (holder.originalCredentialsGet !== undefined) {
              navigator.credentials.get = holder.originalCredentialsGet;
            }
          });
        };
      },
      takeOverCounters: async (device: Device): Promise<void> => {
        const rpId = new URL(baseURL ?? 'https://localhost').hostname;

        for (const credential of await device.context.credentials.get({ rpId })) {
          await context.credentials.delete(credential.id);
          await context.credentials.create(rpId, credential);
        }
      },
      approve: async (): Promise<void> => {
        await context.credentials.install();
      },
      cancel: async (): Promise<void> => {
        await addCancellingAuthenticator(context, page);
      },
    });
    await Promise.all(devices.map((device) => device.context.close()));
  },
});
