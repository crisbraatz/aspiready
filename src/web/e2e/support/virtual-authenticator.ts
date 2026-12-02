import { type BrowserContext, type Page, test as base } from '@playwright/test';

export interface VirtualAuthenticator {
  approve(): Promise<void>;
  cancel(): Promise<void>;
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

export const test = base.extend<{ virtualAuthenticator: VirtualAuthenticator }>({
  virtualAuthenticator: async ({ context, page }, use) => {
    await use({
      approve: async (): Promise<void> => {
        await context.credentials.install();
      },
      cancel: async (): Promise<void> => {
        await addCancellingAuthenticator(context, page);
      },
    });
  },
});
