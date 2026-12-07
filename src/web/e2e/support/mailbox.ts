import {
  type APIRequestContext,
  expect,
  type PlaywrightWorkerArgs,
  test as base,
} from '@playwright/test';

export interface Mailbox {
  readonly installerEmail: string;
  clear(): Promise<void>;
  latestInvitationLink(): Promise<string>;
  messageWithSubject(subject: string): Promise<MailMessage>;
  latestRecoveryCode(options: RecoveryCodeQuery): Promise<string>;
  countMessages(subject: string): Promise<number>;
}

export interface RecoveryCodeQuery {
  readonly subject: string;
  readonly codeLine: RegExp;
  readonly differentFrom?: string;
}

export interface MailMessage {
  readonly subject: string;
  readonly text: string;
  readonly html: string;
}

interface MailpitSearchResponse {
  readonly messages: readonly { readonly ID: string }[];
}

interface MailpitMessage {
  readonly Subject: string;
  readonly Text: string;
  readonly HTML: string;
}

const defaultMailpitUrl = 'http://localhost:8025';
const defaultInstallerEmail = 'installer@example.test';
const invitationLinkPattern = /https:\/\/\S+\/invitation#token=[\w-]+/u;

function mailpitContext(
  playwright: PlaywrightWorkerArgs['playwright'],
): Promise<APIRequestContext> {
  const username = process.env['E2E_MAILPIT_USERNAME'];
  const password = process.env['E2E_MAILPIT_PASSWORD'];

  return playwright.request.newContext({
    baseURL: process.env['E2E_MAILPIT_URL'] ?? defaultMailpitUrl,
    httpCredentials:
      username !== undefined && password !== undefined
        ? { username, password, send: 'always' }
        : undefined,
  });
}

async function latestInvitationLink(
  mailpit: APIRequestContext,
  installerEmail: string,
): Promise<string> {
  const found = { link: '' };

  await expect
    .poll(
      async () => {
        const search = await mailpit.get('/api/v1/search', {
          params: { query: `to:${installerEmail}`, limit: 1 },
        });
        const results = (await search.json()) as MailpitSearchResponse;
        const id = results.messages.at(0)?.ID;

        if (id === undefined) {
          return false;
        }

        const message = (await (
          await mailpit.get(`/api/v1/message/${id}`)
        ).json()) as MailpitMessage;
        found.link = invitationLinkPattern.exec(message.Text)?.[0] ?? '';

        return found.link !== '';
      },
      { message: 'the installer invitation e-mail arrives in the mailbox', timeout: 60_000 },
    )
    .toBe(true);

  return found.link;
}

async function messageWithSubject(
  mailpit: APIRequestContext,
  installerEmail: string,
  subject: string,
): Promise<MailMessage> {
  const found: { message: MailMessage | null } = { message: null };

  await expect
    .poll(
      async () => {
        const search = await mailpit.get('/api/v1/search', {
          params: { query: `to:${installerEmail} subject:"${subject}"`, limit: 1 },
        });
        const results = (await search.json()) as MailpitSearchResponse;
        const id = results.messages.at(0)?.ID;

        if (id === undefined) {
          return false;
        }

        const message = (await (
          await mailpit.get(`/api/v1/message/${id}`)
        ).json()) as MailpitMessage;
        found.message = { subject: message.Subject, text: message.Text, html: message.HTML };

        return true;
      },
      { message: `the e-mail "${subject}" arrives in the mailbox`, timeout: 60_000 },
    )
    .toBe(true);

  if (found.message === null) {
    throw new Error(`The e-mail "${subject}" was not read.`);
  }

  return found.message;
}

async function latestRecoveryCode(
  mailpit: APIRequestContext,
  installerEmail: string,
  query: RecoveryCodeQuery,
): Promise<string> {
  const found = { code: '' };

  await expect
    .poll(
      async () => {
        const search = await mailpit.get('/api/v1/search', {
          params: { query: `to:${installerEmail} subject:"${query.subject}"`, limit: 1 },
        });
        const results = (await search.json()) as MailpitSearchResponse;
        const id = results.messages.at(0)?.ID;

        if (id === undefined) {
          return false;
        }

        const message = (await (
          await mailpit.get(`/api/v1/message/${id}`)
        ).json()) as MailpitMessage;
        found.code = query.codeLine.exec(message.Text)?.[1] ?? '';

        return found.code !== '' && found.code !== query.differentFrom;
      },
      { message: 'a new recovery code arrives in the mailbox', timeout: 60_000 },
    )
    .toBe(true);

  return found.code;
}

async function countMessages(mailpit: APIRequestContext, subject: string): Promise<number> {
  const search = await mailpit.get('/api/v1/search', {
    params: { query: `subject:"${subject}"`, limit: 50 },
  });
  const results = (await search.json()) as MailpitSearchResponse;

  return results.messages.length;
}

export const test = base.extend<{ mailbox: Mailbox }>({
  mailbox: async ({ playwright }, use) => {
    const installerEmail = process.env['E2E_INSTALLER_EMAIL'] ?? defaultInstallerEmail;
    const mailpit = await mailpitContext(playwright);

    await use({
      installerEmail,
      clear: async (): Promise<void> => {
        await mailpit.delete('/api/v1/messages');
      },
      latestInvitationLink: (): Promise<string> => latestInvitationLink(mailpit, installerEmail),
      messageWithSubject: (subject: string): Promise<MailMessage> =>
        messageWithSubject(mailpit, installerEmail, subject),
      latestRecoveryCode: (query: RecoveryCodeQuery): Promise<string> =>
        latestRecoveryCode(mailpit, installerEmail, query),
      countMessages: (subject: string): Promise<number> => countMessages(mailpit, subject),
    });
    await mailpit.dispose();
  },
});
