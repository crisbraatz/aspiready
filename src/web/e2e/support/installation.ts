import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

import { test as mailboxTest } from './mailbox';

const run = promisify(execFile);
const resetTimeoutMilliseconds = 300_000;

async function resetInstallation(): Promise<void> {
  const command = process.env['E2E_RESET_COMMAND'];

  if (command === undefined || command === '') {
    throw new Error('Set E2E_RESET_COMMAND to the command that resets the installation.');
  }

  await run('sh', ['-c', command], { timeout: resetTimeoutMilliseconds });
}

export const test = mailboxTest.extend<{ freshInstallation: undefined }>({
  freshInstallation: async ({ mailbox }, use) => {
    await mailbox.clear();
    await resetInstallation();
    await use(undefined);
  },
});
