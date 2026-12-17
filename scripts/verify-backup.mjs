import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const postgresImage = 'docker.io/library/postgres:19.0';
const rustFsImage = 'docker.io/rustfs/rustfs:1.0.7';
const nodeImage =
  'docker.io/library/node:26.14.0-alpine@sha256:0b8e30cad39525bc7475b098af04fae90f37a981945a51bc129288087ec9129f';

const seededOrganizationDatabaseOne = 'org_11111111111111111111111111111111';
const seededOrganizationDatabaseTwo = 'org_22222222222222222222222222222222';
const seededStorageBucket = 'aspiready';
const backupStorageBucket = 'aspiready-backups';
const healthcheckUrl = 'http://healthcheck:8080/ping';

function logStep(message) {
  console.log(`[verify-backup] ${message}`);
}

function isExecutableAvailable(executableName) {
  const result = spawnSync(executableName, ['--version'], {
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  return !result.error && result.status === 0;
}

function resolveContainerEngine() {
  const configured = process.env.CONTAINER_ENGINE?.trim();
  if (configured) {
    if (!isExecutableAvailable(configured)) {
      throw new Error(`Configured CONTAINER_ENGINE is not available: ${configured}`);
    }
    return configured;
  }

  if (isExecutableAvailable('docker')) {
    return 'docker';
  }

  if (isExecutableAvailable('podman')) {
    return 'podman';
  }

  throw new Error('Neither docker nor podman is available on PATH');
}

function runContainer(
  engine,
  containerArguments,
  { workingDirectory = repositoryRoot, input } = {},
) {
  const result = spawnSync(engine, containerArguments, {
    cwd: workingDirectory,
    input,
    encoding: 'utf8',
    stdio: [input === undefined ? 'ignore' : 'pipe', 'pipe', 'pipe'],
  });

  if (result.error) {
    throw result.error;
  }

  const stdout = result.stdout ?? '';
  const stderr = result.stderr ?? '';
  return {
    status: result.status ?? 1,
    stdout,
    stderr,
    combined: `${stdout}\n${stderr}`,
  };
}

function runContainerChecked(engine, containerArguments, options = {}) {
  const result = runContainer(engine, containerArguments, options);
  assert.equal(
    result.status,
    0,
    `${engine} ${containerArguments.join(' ')} failed with exit ${result.status}:\n${result.combined}`,
  );
  return result;
}

function buildEnvironmentFlags(environmentVariables) {
  const flags = [];
  for (const [key, value] of Object.entries(environmentVariables)) {
    flags.push('-e', `${key}=${value}`);
  }
  return flags;
}

function assertNoSecretsLeaked(output, secretValues, contextLabel) {
  for (const secretValue of secretValues) {
    if (!secretValue) {
      continue;
    }
    assert.equal(
      output.includes(secretValue),
      false,
      `Secret value leaked in output during ${contextLabel}`,
    );
  }
}

function sleep(milliseconds) {
  return new Promise((resolvePromise) => {
    setTimeout(resolvePromise, milliseconds);
  });
}

async function waitUntil(description, checkFunction, timeoutMilliseconds = 60_000) {
  const deadline = Date.now() + timeoutMilliseconds;
  let lastError = null;

  while (Date.now() < deadline) {
    try {
      if (checkFunction()) {
        return;
      }
    } catch (error) {
      lastError = error;
    }
    await sleep(500);
  }

  const detail = lastError instanceof Error ? `: ${lastError.message}` : '';
  throw new Error(`Timed out waiting for ${description}${detail}`);
}

function createHealthcheckServerScript() {
  return [
    "const http = require('node:http');",
    'const events = [];',
    'const server = http.createServer((request, response) => {',
    "  if (request.url === '/health') {",
    "    response.writeHead(200, { 'content-type': 'text/plain' });",
    "    response.end('ok');",
    '    return;',
    '  }',
    "  if (request.url === '/events') {",
    "    response.writeHead(200, { 'content-type': 'application/json' });",
    '    response.end(JSON.stringify(events));',
    '    return;',
    '  }',
    '  events.push(request.url);',
    "  response.writeHead(200, { 'content-type': 'text/plain' });",
    "  response.end('ok');",
    '});',
    "process.on('SIGTERM', () => server.close(() => process.exit(0)));",
    "process.on('SIGINT', () => server.close(() => process.exit(0)));",
    "server.listen(8080, '0.0.0.0');",
  ].join('\n');
}

function readHealthcheckEvents(engine, healthcheckContainer) {
  const result = runContainerChecked(engine, [
    'exec',
    healthcheckContainer,
    'node',
    '-e',
    "fetch('http://127.0.0.1:8080/events').then((response) => response.text()).then((text) => process.stdout.write(text));",
  ]);
  return JSON.parse(result.stdout);
}

function runBackupCommand(
  engine,
  { imageTag, networkName, stateVolumeName, environmentVariables, commandArguments, entrypoint },
) {
  const containerArguments = ['run', '--rm'];
  if (networkName) {
    containerArguments.push('--network', networkName);
  }
  if (stateVolumeName) {
    containerArguments.push('-v', `${stateVolumeName}:/var/lib/backup`);
  }
  if (entrypoint) {
    containerArguments.push('--entrypoint', entrypoint);
  }
  if (environmentVariables) {
    containerArguments.push(...buildEnvironmentFlags(environmentVariables));
  }
  containerArguments.push(imageTag, ...commandArguments);
  return runContainer(engine, containerArguments);
}

function runRclone(engine, { imageTag, networkName, credentials, rcloneArguments, input }) {
  const rcloneEnvironment = {
    RCLONE_CONFIG_RUSTFS_TYPE: 's3',
    RCLONE_CONFIG_RUSTFS_PROVIDER: 'Other',
    RCLONE_CONFIG_RUSTFS_ENDPOINT: 'http://rustfs:9000',
    RCLONE_CONFIG_RUSTFS_ACCESS_KEY_ID: credentials.rustFsAccessKey,
    RCLONE_CONFIG_RUSTFS_SECRET_ACCESS_KEY: credentials.rustFsSecretKey,
    RCLONE_CONFIG_RUSTFS_REGION: 'us-east-1',
    RCLONE_CONFIG_RUSTFS_FORCE_PATH_STYLE: 'true',
    RCLONE_CONFIG_RUSTFS_ENV_AUTH: 'false',
  };

  const containerArguments = [
    'run',
    '--rm',
    ...(input === undefined ? [] : ['-i']),
    '--network',
    networkName,
    '--entrypoint',
    'rclone',
    ...buildEnvironmentFlags(rcloneEnvironment),
    imageTag,
    ...rcloneArguments,
  ];
  return runContainer(engine, containerArguments, { input });
}

function runPostgresSql(engine, postgresContainer, databaseName, sqlStatement) {
  return runContainerChecked(engine, [
    'exec',
    postgresContainer,
    'psql',
    '--username',
    'postgres',
    '--dbname',
    databaseName,
    '--tuples-only',
    '--no-align',
    '--set',
    'ON_ERROR_STOP=1',
    '--command',
    sqlStatement,
  ]);
}

function buildBackupImage(engine, imageTag) {
  logStep(`Building backup image ${imageTag}`);
  runContainerChecked(engine, ['build', '-f', 'src/backup/Dockerfile', '-t', imageTag, 'src']);
}

function verifyImageInvariants(engine, imageTag) {
  logStep('Verifying image invariants (non-root user and pinned tool versions)');

  const userIdResult = runContainerChecked(engine, [
    'run',
    '--rm',
    '--entrypoint',
    'id',
    imageTag,
    '-u',
  ]);
  assert.equal(userIdResult.stdout.trim(), '10001');

  const toolVersionChecks = [
    { entrypoint: 'restic', argument: 'version', pattern: /0\.20\.0/ },
    { entrypoint: 'rclone', argument: 'version', pattern: /1\.76\.1/ },
    { entrypoint: 'supercronic', argument: '-version', pattern: /v0\.2\.52/ },
    { entrypoint: 'pg_dump', argument: '--version', pattern: /19\.0/ },
  ];

  for (const check of toolVersionChecks) {
    const versionResult = runContainerChecked(engine, [
      'run',
      '--rm',
      '--entrypoint',
      check.entrypoint,
      imageTag,
      check.argument,
    ]);
    assert.match(versionResult.combined, check.pattern);
  }
}

function buildValidEnabledEnvironment(credentials) {
  return {
    POSTGRES_PASSWORD: credentials.postgresPassword,
    STORAGE_ACCESS_KEY: credentials.rustFsAccessKey,
    STORAGE_SECRET_KEY: credentials.rustFsSecretKey,
    BACKUP_REPOSITORY: `s3:http://rustfs:9000/${backupStorageBucket}`,
    BACKUP_ENCRYPTION_PASSWORD: credentials.backupEncryptionPassword,
    BACKUP_S3_ACCESS_KEY: credentials.rustFsAccessKey,
    BACKUP_S3_SECRET_KEY: credentials.rustFsSecretKey,
  };
}

async function assertDaemonHealthyAndStop(
  engine,
  containerName,
  { waitDescription, expectedEvent, secretsToProtect, contextLabel },
) {
  await waitUntil(waitDescription, () => {
    const healthResult = runContainer(engine, [
      'exec',
      containerName,
      '/usr/local/bin/aspiready-backup',
      'health',
    ]);
    return healthResult.status === 0;
  });

  const logs = runContainerChecked(engine, ['logs', containerName]);
  assert.match(logs.combined, expectedEvent);
  assertNoSecretsLeaked(logs.combined, secretsToProtect, contextLabel);

  runContainerChecked(engine, ['stop', '--time', '5', containerName]);
  const exitCodeInspect = runContainerChecked(engine, [
    'inspect',
    '--format',
    '{{.State.ExitCode}}',
    containerName,
  ]);
  assert.equal(exitCodeInspect.stdout.trim(), '0');
}

async function verifyDisabledDaemonLifecycle(engine, resources, credentials) {
  logStep('Verifying disabled daemon startup, healthcheck, and clean SIGTERM shutdown');

  const disabledContainer = `aspiready-backup-disabled-${resources.runId}`;
  resources.containers.push(disabledContainer);

  runContainerChecked(engine, [
    'run',
    '-d',
    '--name',
    disabledContainer,
    ...buildEnvironmentFlags({
      POSTGRES_PASSWORD: credentials.postgresPassword,
      STORAGE_ACCESS_KEY: credentials.rustFsAccessKey,
      STORAGE_SECRET_KEY: credentials.rustFsSecretKey,
      BACKUP_REPOSITORY: '',
      BACKUP_ENCRYPTION_PASSWORD: '',
      BACKUP_S3_ACCESS_KEY: '',
      BACKUP_S3_SECRET_KEY: '',
    }),
    resources.imageTag,
    'daemon',
  ]);

  await assertDaemonHealthyAndStop(engine, disabledContainer, {
    waitDescription: 'disabled backup daemon healthcheck',
    expectedEvent: /backup\.disabled/,
    secretsToProtect: [credentials.postgresPassword, credentials.rustFsSecretKey],
    contextLabel: 'disabled daemon logs',
  });
}

async function verifyEnabledDaemonLifecycle(engine, resources, credentials) {
  logStep('Verifying enabled daemon startup, healthcheck, and clean SIGTERM shutdown');

  const enabledContainer = `aspiready-backup-enabled-${resources.runId}`;
  resources.containers.push(enabledContainer);

  runContainerChecked(engine, [
    'run',
    '-d',
    '--name',
    enabledContainer,
    ...buildEnvironmentFlags({
      ...buildValidEnabledEnvironment(credentials),
      BACKUP_SCHEDULE: '0 3 * * *',
      BACKUP_CHECK_SCHEDULE: '0 4 * * 0',
    }),
    resources.imageTag,
    'daemon',
  ]);

  await assertDaemonHealthyAndStop(engine, enabledContainer, {
    waitDescription: 'enabled backup daemon healthcheck',
    expectedEvent: /backup\.daemon\.started/,
    secretsToProtect: [
      credentials.postgresPassword,
      credentials.rustFsSecretKey,
      credentials.backupEncryptionPassword,
    ],
    contextLabel: 'enabled daemon logs',
  });
}

function assertValidationFails(
  engine,
  imageTag,
  { label, environmentVariables, expectedEvent, secretsToProtect = [] },
) {
  const result = runBackupCommand(engine, {
    imageTag,
    environmentVariables,
    commandArguments: ['daemon'],
  });
  assert.notEqual(result.status, 0, `${label} should fail validation`);
  assert.match(result.combined, expectedEvent, `${label} emitted unexpected output`);
  assertNoSecretsLeaked(result.combined, secretsToProtect, label);
}

function verifyConfigValidationRejections(engine, imageTag, credentials, sharedSecrets) {
  const validEnabledEnvironment = buildValidEnabledEnvironment(credentials);
  const configCases = [
    {
      label: 'partial config while disabled',
      environmentVariables: {
        BACKUP_REPOSITORY: '',
        BACKUP_ENCRYPTION_PASSWORD: credentials.backupEncryptionPassword,
      },
      expectedEvent: /backup\.config\.invalid/,
      secretsToProtect: [credentials.backupEncryptionPassword],
    },
    {
      label: 'healthcheck URL while disabled',
      environmentVariables: {
        BACKUP_REPOSITORY: '',
        BACKUP_HEALTHCHECK_URL: healthcheckUrl,
      },
      expectedEvent: /backup\.config\.invalid/,
      secretsToProtect: [healthcheckUrl],
    },
    {
      label: 'missing S3 keys for s3 repository',
      environmentVariables: {
        ...validEnabledEnvironment,
        BACKUP_S3_ACCESS_KEY: '',
        BACKUP_S3_SECRET_KEY: '',
      },
      expectedEvent: /backup\.config\.invalid/,
      secretsToProtect: sharedSecrets,
    },
    {
      label: 'orphan S3 keys on non-s3 repository',
      environmentVariables: {
        ...validEnabledEnvironment,
        BACKUP_REPOSITORY: '/tmp/local-repo',
        BACKUP_S3_ACCESS_KEY: 'orphan',
        BACKUP_S3_SECRET_KEY: '',
      },
      expectedEvent: /backup\.config\.invalid/,
      secretsToProtect: sharedSecrets,
    },
    {
      label: 'invalid healthcheck URL scheme',
      environmentVariables: {
        ...validEnabledEnvironment,
        BACKUP_HEALTHCHECK_URL: 'file:///etc/passwd',
      },
      expectedEvent: /backup\.config\.invalid/,
      secretsToProtect: sharedSecrets,
    },
  ];

  for (const validationCase of configCases) {
    assertValidationFails(engine, imageTag, validationCase);
  }
}

function verifyCronValidationRejections(engine, imageTag, credentials, sharedSecrets) {
  const validEnabledEnvironment = buildValidEnabledEnvironment(credentials);
  const cronSchedules = [
    ['malformed cron schedule', 'not-a-cron'],
    ['single-line cron command injection', '0 3 * * * env #'],
    ['macro cron command injection', '@daily id #'],
    ['multi-line cron command injection', '0 3 * * *\n* * * * * id'],
  ];

  for (const [label, schedule] of cronSchedules) {
    assertValidationFails(engine, imageTag, {
      label,
      environmentVariables: {
        ...validEnabledEnvironment,
        BACKUP_SCHEDULE: schedule,
      },
      expectedEvent: /backup\.daemon\.invalid_schedule/,
      secretsToProtect: sharedSecrets,
    });
  }
}

function verifyValidationRejections(engine, resources, credentials) {
  logStep('Verifying configuration fail-fast validation and cron injection rejections');

  const sharedSecrets = [
    credentials.postgresPassword,
    credentials.rustFsSecretKey,
    credentials.backupEncryptionPassword,
  ];
  verifyConfigValidationRejections(engine, resources.imageTag, credentials, sharedSecrets);
  verifyCronValidationRejections(engine, resources.imageTag, credentials, sharedSecrets);
}

async function waitForEndToEndDependencies(engine, resources) {
  await waitUntil('HTTP healthcheck recorder readiness', () => {
    const result = runContainer(engine, [
      'exec',
      resources.healthcheckContainer,
      'node',
      '-e',
      "fetch('http://127.0.0.1:8080/health').then((response) => process.exit(response.ok ? 0 : 1)).catch(() => process.exit(1));",
    ]);
    return result.status === 0;
  });

  await waitUntil('PostgreSQL 19 readiness', () => {
    const result = runContainer(engine, [
      'exec',
      resources.postgresContainer,
      'pg_isready',
      '--host',
      '127.0.0.1',
      '--username',
      'postgres',
    ]);
    return result.status === 0;
  });

  await waitUntil('RustFS 1.0.7 readiness', () => {
    const result = runContainer(engine, [
      'exec',
      resources.healthcheckContainer,
      'node',
      '-e',
      "fetch('http://rustfs:9000/health').then((response) => process.exit(response.ok ? 0 : 1)).catch(() => process.exit(1));",
    ]);
    return result.status === 0;
  });
}

async function startEndToEndDependencies(engine, resources, credentials) {
  logStep('Starting isolated network, PostgreSQL 19, RustFS 1.0.7, and HTTP healthcheck recorder');

  runContainerChecked(engine, ['network', 'create', resources.networkName]);
  runContainerChecked(engine, ['volume', 'create', resources.stateVolumeName]);
  runContainerChecked(engine, ['volume', 'create', resources.rustFsVolumeName]);

  resources.containers.push(
    resources.postgresContainer,
    resources.rustFsContainer,
    resources.healthcheckContainer,
  );

  runContainerChecked(engine, [
    'run',
    '-d',
    '--name',
    resources.postgresContainer,
    '--network',
    resources.networkName,
    '--network-alias',
    'postgres',
    ...buildEnvironmentFlags({
      POSTGRES_USER: 'postgres',
      POSTGRES_PASSWORD: credentials.postgresPassword,
    }),
    postgresImage,
  ]);

  runContainerChecked(engine, [
    'run',
    '-d',
    '--name',
    resources.rustFsContainer,
    '--network',
    resources.networkName,
    '--network-alias',
    'rustfs',
    '-v',
    `${resources.rustFsVolumeName}:/data`,
    ...buildEnvironmentFlags({
      RUSTFS_ACCESS_KEY: credentials.rustFsAccessKey,
      RUSTFS_SECRET_KEY: credentials.rustFsSecretKey,
    }),
    rustFsImage,
  ]);

  runContainerChecked(engine, [
    'run',
    '-d',
    '--name',
    resources.healthcheckContainer,
    '--network',
    resources.networkName,
    '--network-alias',
    'healthcheck',
    nodeImage,
    'node',
    '-e',
    createHealthcheckServerScript(),
  ]);

  await waitForEndToEndDependencies(engine, resources);
}

function seedPostgresCluster(engine, postgresContainer) {
  logStep('Seeding PostgreSQL role and databases');

  runPostgresSql(engine, postgresContainer, 'postgres', 'CREATE ROLE app_reader LOGIN;');
  runPostgresSql(engine, postgresContainer, 'postgres', 'CREATE DATABASE platform;');
  runPostgresSql(
    engine,
    postgresContainer,
    'postgres',
    `CREATE DATABASE ${seededOrganizationDatabaseOne};`,
  );
  runPostgresSql(
    engine,
    postgresContainer,
    'postgres',
    `CREATE DATABASE ${seededOrganizationDatabaseTwo};`,
  );

  runPostgresSql(
    engine,
    postgresContainer,
    'platform',
    "CREATE TABLE installations (id INT PRIMARY KEY, label TEXT NOT NULL); INSERT INTO installations (id, label) VALUES (1, 'initial-installation');",
  );
  runPostgresSql(
    engine,
    postgresContainer,
    seededOrganizationDatabaseOne,
    "CREATE TABLE notes (id INT PRIMARY KEY, body TEXT NOT NULL); INSERT INTO notes (id, body) VALUES (1, 'org-one-note');",
  );
  runPostgresSql(
    engine,
    postgresContainer,
    seededOrganizationDatabaseTwo,
    "CREATE TABLE notes (id INT PRIMARY KEY, body TEXT NOT NULL); INSERT INTO notes (id, body) VALUES (1, 'org-two-note');",
  );
}

function seedRustFsStorage(engine, resources, credentials, seededObjects) {
  logStep('Seeding RustFS application bucket and backup repository bucket');

  const createApplicationBucketResult = runRclone(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    credentials,
    rcloneArguments: ['mkdir', `rustfs:${seededStorageBucket}`],
  });
  assert.equal(createApplicationBucketResult.status, 0, createApplicationBucketResult.combined);

  const createBackupBucketResult = runRclone(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    credentials,
    rcloneArguments: ['mkdir', `rustfs:${backupStorageBucket}`],
  });
  assert.equal(createBackupBucketResult.status, 0, createBackupBucketResult.combined);

  for (const [objectKey, content] of Object.entries(seededObjects)) {
    const uploadResult = runRclone(engine, {
      imageTag: resources.imageTag,
      networkName: resources.networkName,
      credentials,
      rcloneArguments: ['rcat', `rustfs:${seededStorageBucket}/${objectKey}`],
      input: content,
    });
    assert.equal(uploadResult.status, 0, uploadResult.combined);
  }
}

function readResticSnapshotsJson(engine, resources, backupEnvironment) {
  const resticResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    entrypoint: 'restic',
    environmentVariables: {
      RESTIC_REPOSITORY: backupEnvironment.BACKUP_REPOSITORY,
      RESTIC_PASSWORD: backupEnvironment.BACKUP_ENCRYPTION_PASSWORD,
      RESTIC_CACHE_DIR: '/var/lib/backup/restic-cache',
      AWS_ACCESS_KEY_ID: backupEnvironment.BACKUP_S3_ACCESS_KEY,
      AWS_SECRET_ACCESS_KEY: backupEnvironment.BACKUP_S3_SECRET_KEY,
      AWS_DEFAULT_REGION: backupEnvironment.BACKUP_S3_REGION,
    },
    commandArguments: ['snapshots', '--tag', 'aspiready', '--json'],
  });
  assert.equal(resticResult.status, 0, resticResult.combined);
  return JSON.parse(resticResult.stdout);
}

function wipeClusterAndStorage(engine, resources, credentials) {
  logStep('Wiping PostgreSQL databases, custom role, and RustFS application bucket');

  for (const databaseName of [
    'platform',
    seededOrganizationDatabaseOne,
    seededOrganizationDatabaseTwo,
  ]) {
    runPostgresSql(
      engine,
      resources.postgresContainer,
      'postgres',
      `DROP DATABASE IF EXISTS ${databaseName} WITH (FORCE);`,
    );
  }
  runPostgresSql(
    engine,
    resources.postgresContainer,
    'postgres',
    'DROP ROLE IF EXISTS app_reader;',
  );

  const remainingDatabases = runPostgresSql(
    engine,
    resources.postgresContainer,
    'postgres',
    "SELECT datname FROM pg_database WHERE NOT datistemplate AND datname <> 'postgres';",
  ).stdout.trim();
  assert.equal(remainingDatabases, '');

  const purgeResult = runRclone(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    credentials,
    rcloneArguments: ['purge', `rustfs:${seededStorageBucket}`],
  });
  assert.equal(purgeResult.status, 0, purgeResult.combined);

  const listAfterPurge = runRclone(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    credentials,
    rcloneArguments: ['lsf', `rustfs:${seededStorageBucket}`],
  });
  assert.notEqual(listAfterPurge.status, 0);
}

function verifyRestoredState(engine, resources, credentials, seededObjects) {
  logStep('Verifying restored PostgreSQL databases, role, and RustFS objects');

  const restoredRole = runPostgresSql(
    engine,
    resources.postgresContainer,
    'postgres',
    "SELECT rolname FROM pg_roles WHERE rolname = 'app_reader';",
  ).stdout.trim();
  assert.equal(restoredRole, 'app_reader');

  const platformRows = runPostgresSql(
    engine,
    resources.postgresContainer,
    'platform',
    'SELECT id, label FROM installations ORDER BY id;',
  ).stdout.trim();
  assert.equal(platformRows, '1|initial-installation\n2|second-backup-installation');

  const organizationOneRows = runPostgresSql(
    engine,
    resources.postgresContainer,
    seededOrganizationDatabaseOne,
    'SELECT id, body FROM notes ORDER BY id;',
  ).stdout.trim();
  assert.equal(organizationOneRows, '1|org-one-note');

  const organizationTwoRows = runPostgresSql(
    engine,
    resources.postgresContainer,
    seededOrganizationDatabaseTwo,
    'SELECT id, body FROM notes ORDER BY id;',
  ).stdout.trim();
  assert.equal(organizationTwoRows, '1|org-two-note');

  for (const [objectKey, expectedContent] of Object.entries(seededObjects)) {
    const readResult = runRclone(engine, {
      imageTag: resources.imageTag,
      networkName: resources.networkName,
      credentials,
      rcloneArguments: ['cat', `rustfs:${seededStorageBucket}/${objectKey}`],
    });
    assert.equal(readResult.status, 0, readResult.combined);
    assert.equal(readResult.stdout, expectedContent);
  }
}

function verifyInitialBackupAndCheck(engine, resources, backupEnvironment, trackedSecrets) {
  logStep('Running Backup 1 and verifying health, snapshots, check, and healthcheck pings');

  const backupOneResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['backup'],
  });
  assert.equal(backupOneResult.status, 0, backupOneResult.combined);
  assertNoSecretsLeaked(backupOneResult.combined, trackedSecrets, 'backup 1');

  const healthAfterBackupOne = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    commandArguments: ['health'],
  });
  assert.equal(healthAfterBackupOne.status, 0, healthAfterBackupOne.combined);

  const snapshotsAfterBackupOne = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['snapshots'],
  });
  assert.equal(snapshotsAfterBackupOne.status, 0, snapshotsAfterBackupOne.combined);
  assertNoSecretsLeaked(
    snapshotsAfterBackupOne.combined,
    trackedSecrets,
    'snapshots after backup 1',
  );

  const snapshotsJsonOne = readResticSnapshotsJson(engine, resources, backupEnvironment);
  assert.equal(snapshotsJsonOne.length, 1);

  const checkResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['check'],
  });
  assert.equal(checkResult.status, 0, checkResult.combined);
  assertNoSecretsLeaked(checkResult.combined, trackedSecrets, 'check');

  const eventsAfterBackupOne = readHealthcheckEvents(engine, resources.healthcheckContainer);
  assert.deepEqual(eventsAfterBackupOne, ['/ping/start', '/ping']);

  return snapshotsJsonOne[0].id;
}

function verifyRetentionPruning(
  engine,
  resources,
  backupEnvironment,
  trackedSecrets,
  firstSnapshotId,
) {
  logStep('Inserting second row, running Backup 2 (backup-now) with GFS prune to 1 snapshot');

  runPostgresSql(
    engine,
    resources.postgresContainer,
    'platform',
    "INSERT INTO installations (id, label) VALUES (2, 'second-backup-installation');",
  );

  const backupTwoResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: {
      ...backupEnvironment,
      BACKUP_KEEP_DAILY: '1',
      BACKUP_KEEP_WEEKLY: '0',
      BACKUP_KEEP_MONTHLY: '0',
    },
    commandArguments: ['backup-now'],
  });
  assert.equal(backupTwoResult.status, 0, backupTwoResult.combined);
  assertNoSecretsLeaked(backupTwoResult.combined, trackedSecrets, 'backup 2');

  const snapshotsJsonTwo = readResticSnapshotsJson(engine, resources, backupEnvironment);
  assert.equal(snapshotsJsonTwo.length, 1);
  assert.notEqual(snapshotsJsonTwo[0].id, firstSnapshotId);
}

function verifyFailedBackupMarksUnhealthy(engine, resources, backupEnvironment, trackedSecrets) {
  logStep('Verifying backup failure marks health unhealthy and pings /ping/fail');

  const wrongPostgresPassword = `wrong-pg-secret-${resources.runId}`;
  const failedBackupResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: {
      ...backupEnvironment,
      POSTGRES_PASSWORD: wrongPostgresPassword,
    },
    commandArguments: ['backup'],
  });
  assert.notEqual(failedBackupResult.status, 0);
  assertNoSecretsLeaked(
    failedBackupResult.combined,
    [...trackedSecrets, wrongPostgresPassword],
    'failed backup',
  );

  const healthAfterFailure = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    commandArguments: ['health'],
  });
  assert.equal(healthAfterFailure.status, 1);

  const eventsAfterFailure = readHealthcheckEvents(engine, resources.healthcheckContainer);
  assert.equal(eventsAfterFailure.includes('/ping/fail'), true);
}

function verifyInPlaceRestore(
  engine,
  resources,
  credentials,
  backupEnvironment,
  trackedSecrets,
  seededObjects,
) {
  logStep('Verifying in-place restore overwrites live databases and removes rogue bucket objects');

  runPostgresSql(
    engine,
    resources.postgresContainer,
    'platform',
    "UPDATE installations SET label = 'mutated-before-in-place-restore' WHERE id = 1;",
  );

  const rogueObjectKey = 'orgs/1/logo/rogue.png';
  const uploadRogueResult = runRclone(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    credentials,
    rcloneArguments: ['rcat', `rustfs:${seededStorageBucket}/${rogueObjectKey}`],
    input: `rogue-payload-${resources.runId}`,
  });
  assert.equal(uploadRogueResult.status, 0, uploadRogueResult.combined);

  const inPlaceRestoreResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['restore', 'latest', '--confirm-destructive'],
  });
  assert.equal(inPlaceRestoreResult.status, 0, inPlaceRestoreResult.combined);
  assertNoSecretsLeaked(inPlaceRestoreResult.combined, trackedSecrets, 'in-place restore');

  verifyRestoredState(engine, resources, credentials, seededObjects);

  const remainingObjectsResult = runRclone(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    credentials,
    rcloneArguments: ['lsf', '--recursive', '--files-only', `rustfs:${seededStorageBucket}`],
  });
  assert.equal(remainingObjectsResult.status, 0, remainingObjectsResult.combined);
  const remainingObjects = remainingObjectsResult.stdout
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
    .sort();
  assert.deepEqual(
    remainingObjects,
    Object.keys(seededObjects).sort(),
    'rclone sync should remove rogue object',
  );
}

function verifyWipeAndRestore(
  engine,
  resources,
  credentials,
  backupEnvironment,
  trackedSecrets,
  seededObjects,
) {
  logStep('Verifying restore guards and full destructive restore after cluster and bucket wipe');

  const restoreGuardResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['restore', 'latest'],
  });
  assert.equal(restoreGuardResult.status, 2);

  const invalidSnapshotIdResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['restore', '--evil', '--confirm-destructive'],
  });
  assert.equal(invalidSnapshotIdResult.status, 2);

  wipeClusterAndStorage(engine, resources, credentials);

  const restoreResult = runBackupCommand(engine, {
    imageTag: resources.imageTag,
    networkName: resources.networkName,
    stateVolumeName: resources.stateVolumeName,
    environmentVariables: backupEnvironment,
    commandArguments: ['restore', 'latest', '--confirm-destructive'],
  });
  assert.equal(restoreResult.status, 0, restoreResult.combined);
  assertNoSecretsLeaked(restoreResult.combined, trackedSecrets, 'wipe and restore');

  verifyRestoredState(engine, resources, credentials, seededObjects);
}

function buildBackupEnvironment(credentials) {
  return {
    POSTGRES_HOST: 'postgres',
    POSTGRES_PORT: '5432',
    POSTGRES_USER: 'postgres',
    POSTGRES_PASSWORD: credentials.postgresPassword,
    STORAGE_SERVICE_URL: 'http://rustfs:9000',
    STORAGE_ACCESS_KEY: credentials.rustFsAccessKey,
    STORAGE_SECRET_KEY: credentials.rustFsSecretKey,
    STORAGE_BUCKET: seededStorageBucket,
    BACKUP_REPOSITORY: `s3:http://rustfs:9000/${backupStorageBucket}`,
    BACKUP_ENCRYPTION_PASSWORD: credentials.backupEncryptionPassword,
    BACKUP_S3_ACCESS_KEY: credentials.rustFsAccessKey,
    BACKUP_S3_SECRET_KEY: credentials.rustFsSecretKey,
    BACKUP_S3_REGION: 'us-east-1',
    BACKUP_HEALTHCHECK_URL: healthcheckUrl,
  };
}

async function verifyEndToEndBackupAndRestore(engine, resources, credentials) {
  await startEndToEndDependencies(engine, resources, credentials);

  const seededObjects = {
    'orgs/1/logo/logo.png': `png-logo-payload-${resources.runId}`,
    'accounts/1/photo/avatar.webp': `webp-avatar-payload-${resources.runId}`,
  };

  seedPostgresCluster(engine, resources.postgresContainer);
  seedRustFsStorage(engine, resources, credentials, seededObjects);

  const backupEnvironment = buildBackupEnvironment(credentials);
  const trackedSecrets = [
    credentials.postgresPassword,
    credentials.rustFsSecretKey,
    credentials.backupEncryptionPassword,
    backupEnvironment.BACKUP_S3_SECRET_KEY,
    healthcheckUrl,
  ];

  const firstSnapshotId = verifyInitialBackupAndCheck(
    engine,
    resources,
    backupEnvironment,
    trackedSecrets,
  );
  verifyRetentionPruning(engine, resources, backupEnvironment, trackedSecrets, firstSnapshotId);
  verifyFailedBackupMarksUnhealthy(engine, resources, backupEnvironment, trackedSecrets);
  verifyInPlaceRestore(
    engine,
    resources,
    credentials,
    backupEnvironment,
    trackedSecrets,
    seededObjects,
  );
  verifyWipeAndRestore(
    engine,
    resources,
    credentials,
    backupEnvironment,
    trackedSecrets,
    seededObjects,
  );
}

function cleanupResources(engine, resources) {
  logStep('Cleaning up containers, volumes, network, and temporary image');

  for (const containerName of resources.containers) {
    runContainer(engine, ['rm', '-f', containerName]);
  }

  for (const volumeName of [resources.stateVolumeName, resources.rustFsVolumeName]) {
    runContainer(engine, ['volume', 'rm', '-f', volumeName]);
  }

  runContainer(engine, ['network', 'rm', resources.networkName]);
  runContainer(engine, ['rmi', '-f', resources.imageTag]);
}

async function main() {
  const engine = resolveContainerEngine();
  const runId = randomBytes(4).toString('hex');

  const resources = {
    runId,
    imageTag: `aspiready-backup:verify-${runId}`,
    networkName: `aspiready-backup-verify-net-${runId}`,
    stateVolumeName: `aspiready-backup-verify-state-${runId}`,
    rustFsVolumeName: `aspiready-backup-verify-rustfs-${runId}`,
    postgresContainer: `aspiready-backup-postgres-${runId}`,
    rustFsContainer: `aspiready-backup-rustfs-${runId}`,
    healthcheckContainer: `aspiready-backup-healthcheck-${runId}`,
    containers: [],
  };

  const credentials = {
    postgresPassword: `pg-secret-${randomBytes(8).toString('hex')}`,
    rustFsAccessKey: `rustfsaccess${randomBytes(6).toString('hex')}`,
    rustFsSecretKey: `rustfs-secret-${randomBytes(12).toString('hex')}`,
    backupEncryptionPassword: `restic-pass-${randomBytes(12).toString('hex')}`,
  };

  logStep(`Using container engine: ${engine}`);

  try {
    buildBackupImage(engine, resources.imageTag);
    verifyImageInvariants(engine, resources.imageTag);
    await verifyDisabledDaemonLifecycle(engine, resources, credentials);
    await verifyEnabledDaemonLifecycle(engine, resources, credentials);
    verifyValidationRejections(engine, resources, credentials);
    await verifyEndToEndBackupAndRestore(engine, resources, credentials);
    logStep('All automated backup and restore verifications passed');
  } finally {
    cleanupResources(engine, resources);
  }
}

await main();
