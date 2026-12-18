import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import {
  existsSync,
  mkdtempSync,
  mkdirSync,
  readdirSync,
  readFileSync,
  rmSync,
  writeFileSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative, resolve } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

import {
  buildPlan,
  computeCiTimeoutMinutes,
  computeRunTimeoutMinutes,
  formatGitHubOutputs,
  loadConfig,
  normalizePath,
  parseArgs,
  resolveChangedFiles,
  resolveCommand,
  resolveTier,
} from './test-tiers.mjs';

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const config = loadConfig(resolve(repositoryRoot, 'scripts/test-tiers.config.json'));

function walkFiles(
  directory,
  predicate,
  ignoredDirectories = new Set(['bin', 'obj', 'TestResults', 'node_modules']),
) {
  const results = [];

  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    if (entry.isDirectory()) {
      if (!ignoredDirectories.has(entry.name)) {
        results.push(...walkFiles(resolve(directory, entry.name), predicate, ignoredDirectories));
      }
      continue;
    }

    if (!entry.isFile()) {
      continue;
    }

    const fullPath = resolve(directory, entry.name);
    if (predicate(fullPath, entry.name)) {
      results.push(fullPath);
    }
  }

  return results;
}

function scanBackendTestFiles() {
  const testsDirectory = resolve(repositoryRoot, 'tests/Aspiready.Tests');
  const files = walkFiles(testsDirectory, (_fullPath, name) => name.endsWith('Tests.cs'));

  return files.map((filePath) => {
    const content = readFileSync(filePath, 'utf8');
    const namespaceMatch = content.match(/namespace\s+([^;\s{]+)/);
    const classMatch = content.match(
      /(?:public|internal)?\s*(?:sealed|abstract|partial|static|\s)*class\s+(\w+)/,
    );
    const hasUnit = /\[Trait\s*\(\s*"Category"\s*,\s*"Unit"\s*\)\]/.test(content);
    const hasIntegration = /\[Trait\s*\(\s*"Category"\s*,\s*"Integration"\s*\)\]/.test(content);
    const fullName = namespaceMatch && classMatch ? `${namespaceMatch[1]}.${classMatch[1]}` : '';

    return {
      filePath: normalizePath(relative(repositoryRoot, filePath)),
      fullName,
      hasUnit,
      hasIntegration,
    };
  });
}

function runGitChecked(workingDirectory, gitArguments) {
  const result = spawnSync('git', gitArguments, {
    cwd: workingDirectory,
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'pipe'],
  });

  assert.equal(
    result.status,
    0,
    `git ${gitArguments.join(' ')} failed: ${result.stderr || result.stdout}`,
  );

  return result.stdout.trim();
}

function createTemporaryGitRepository() {
  const temporaryDirectory = mkdtempSync(join(tmpdir(), 'aspiready-test-tiers-'));

  runGitChecked(temporaryDirectory, ['init', '-b', 'main']);
  runGitChecked(temporaryDirectory, ['config', 'user.email', 'test@example.test']);
  runGitChecked(temporaryDirectory, ['config', 'user.name', 'Test Runner']);

  return temporaryDirectory;
}

test('gitignore ignores macOS Icon\\r and tracks shared icon component', () => {
  const iconCarriageReturnResult = spawnSync('git', ['check-ignore', '-v', '--stdin'], {
    cwd: repositoryRoot,
    input: 'Icon\r\n',
    encoding: 'utf8',
  });
  assert.equal(iconCarriageReturnResult.status, 0);
  assert.match(iconCarriageReturnResult.stdout, /\.gitignore:\d+:Icon\r/);

  const angularIconResult = spawnSync(
    'git',
    ['check-ignore', '-v', 'src/web/src/app/shared/icon/icon.ts'],
    {
      cwd: repositoryRoot,
      encoding: 'utf8',
    },
  );
  assert.equal(angularIconResult.status, 1);
});

test('every C# test file declares Unit or Integration Category trait', () => {
  const testFiles = scanBackendTestFiles();
  assert.ok(testFiles.length > 200);

  const missing = testFiles.filter((file) => !file.hasUnit && !file.hasIntegration);
  assert.deepEqual(
    missing.map((file) => file.filePath),
    [],
  );

  const unnamed = testFiles.filter((file) => !file.fullName);
  assert.deepEqual(
    unnamed.map((file) => file.filePath),
    [],
  );
});

test('backend areas form a disjoint and exhaustive partition of all integration test classes', () => {
  const integrationClasses = scanBackendTestFiles().filter((file) => file.hasIntegration);
  assert.equal(integrationClasses.length, 176);

  const areaEntries = Object.entries(config.backend.areas);
  assert.equal(areaEntries.length, 6);

  const missing = [];
  const overlapping = [];

  for (const item of integrationClasses) {
    const matchedAreas = areaEntries
      .filter(([, area]) =>
        area.namespaces.some((namespacePrefix) => item.fullName.startsWith(namespacePrefix)),
      )
      .map(([id]) => id);

    if (matchedAreas.length === 0) {
      missing.push(item.fullName);
    } else if (matchedAreas.length > 1) {
      overlapping.push({ className: item.fullName, areas: matchedAreas });
    }
  }

  assert.deepEqual(missing, []);
  assert.deepEqual(overlapping, []);
});

test('every non-visual E2E spec is covered by at least one configured E2E area', () => {
  const e2eDirectory = resolve(repositoryRoot, 'src/web/e2e');
  const webDirectory = resolve(repositoryRoot, 'src/web');
  const specFiles = walkFiles(e2eDirectory, (_fullPath, name) => name.endsWith('.spec.ts'))
    .map((filePath) => normalizePath(relative(webDirectory, filePath)))
    .filter((relativePath) => !relativePath.startsWith('e2e/visual/'));

  assert.ok(specFiles.length >= 50);

  const areaSpecs = Object.values(config.e2e.areas).flatMap((area) => area.specs);
  const uncovered = specFiles.filter(
    (specPath) =>
      !areaSpecs.some(
        (configured) => specPath === configured || specPath.startsWith(`${configured}/`),
      ),
  );

  assert.deepEqual(uncovered, []);
});

test('smoke targets, layout specs, and measured minutes in config are valid', () => {
  const integrationClassNames = new Set(
    scanBackendTestFiles()
      .filter((file) => file.hasIntegration)
      .map((file) => file.fullName),
  );

  assert.ok(config.backend.smoke.classes.length > 0);
  for (const smokeClass of config.backend.smoke.classes) {
    assert.ok(
      integrationClassNames.has(smokeClass),
      `Smoke class missing from integration tests: ${smokeClass}`,
    );
  }

  const webDirectory = resolve(repositoryRoot, 'src/web');
  for (const spec of [...config.e2e.smoke.specs, ...config.e2e.layoutSpecs]) {
    assert.ok(
      existsSync(resolve(webDirectory, spec)),
      `Configured E2E spec missing on disk: ${spec}`,
    );
  }

  assert.ok(config.timeouts.fast.backendUnitMeasuredMinutes > 0);
  assert.ok(config.timeouts.fast.frontendMeasuredMinutes > 0);
  assert.ok(config.backend.smoke.measuredMinutes > 0);
  assert.ok(config.e2e.smoke.measuredMinutes > 0);
  assert.ok(config.e2e.fullMeasuredMinutes > 0);
  assert.ok(config.e2e.visualMeasuredMinutes > 0);

  for (const [id, area] of Object.entries(config.backend.areas)) {
    assert.ok(area.measuredMinutes > 0, `Backend area ${id} must have measuredMinutes > 0`);
  }

  for (const [id, area] of Object.entries(config.e2e.areas)) {
    assert.ok(area.measuredMinutes > 0, `E2E area ${id} must have measuredMinutes > 0`);
  }
});

test('docs-only changes skip integration and E2E tiers', () => {
  const plan = buildPlan({
    tier: 'affected',
    changedFiles: ['README.md', 'docs/deploy.md', '.tailor/project.md', '.github/dependabot.yml'],
    config,
  });

  assert.equal(plan.tier, 'affected');
  assert.equal(plan.runBackend, false);
  assert.deepEqual(plan.backendJobs, []);
  assert.equal(plan.runE2e, false);
  assert.deepEqual(plan.e2eJobs, []);
});

test('single feature change targets notes area plus deduplicated smoke with short timeouts', () => {
  const fullPlan = buildPlan({ tier: 'full', config });
  const plan = buildPlan({
    tier: 'affected',
    changedFiles: ['src/Aspiready.Core/Features/Notes/Note.cs'],
    config,
  });

  assert.equal(plan.runBackend, true);
  assert.equal(plan.backendJobs.length, 1);
  assert.equal(plan.backendJobs[0].id, 'notes');
  assert.deepEqual(plan.backendJobs[0].areas, ['notes']);
  assert.ok(
    !plan.backendJobs[0].smokeClasses.includes('Aspiready.Tests.Features.Notes.NoteIsolationTests'),
  );
  assert.equal(plan.backendJobs[0].smokeClasses.length, 4);
  assert.ok(plan.backendJobs[0].filter.startsWith('Category=Integration&('));
  assert.ok(
    plan.backendJobs[0].filter.includes('FullyQualifiedName~Aspiready.Tests.Features.Notes.'),
  );

  const totalFullBackendMinutes = fullPlan.backendJobs.reduce(
    (sum, job) => sum + job.testTimeoutMinutes,
    0,
  );
  assert.ok(plan.backendJobs[0].testTimeoutMinutes < totalFullBackendMinutes);

  assert.equal(plan.runE2e, true);
  assert.equal(plan.e2eJobs.length, 1);
  assert.ok(plan.e2eJobs[0].specs.includes('e2e/notes'));
  assert.ok(plan.e2eJobs[0].specs.includes('e2e/accounts/sign-in.spec.ts'));
  assert.ok(plan.e2eJobs[0].specs.includes('e2e/shell/app-shell.spec.ts'));
  assert.ok(!plan.e2eJobs[0].specs.includes('e2e/notes/notes-isolation.spec.ts'));
  assert.ok(plan.e2eJobs[0].globalTimeoutMs < config.e2e.fullMeasuredMinutes * 60_000);
});

test('shared backend infra change fans out to all 6 parallel backend areas and sharded E2E', () => {
  const plan = buildPlan({
    tier: 'affected',
    changedFiles: ['src/Aspiready.Api/Program.cs'],
    config,
  });

  assert.equal(plan.runBackend, true);
  assert.equal(plan.backendJobs.length, 6);
  assert.deepEqual(
    plan.backendJobs.map((job) => job.id),
    Object.keys(config.backend.areas),
  );
  assert.equal(plan.runE2e, true);
  assert.equal(plan.e2eJobs.length, config.e2e.shards);
});

test('shared web infra change expands to sharded E2E and backend smoke', () => {
  const plan = buildPlan({
    tier: 'affected',
    changedFiles: ['src/web/src/app/shared/icon/icon.ts'],
    config,
  });

  assert.equal(plan.runE2e, true);
  assert.equal(plan.e2eJobs.length, config.e2e.shards);
  assert.equal(plan.runBackend, true);
  assert.equal(plan.backendJobs.length, 1);
  assert.equal(plan.backendJobs[0].id, 'smoke');
  assert.equal(plan.backendJobs[0].smokeClasses.length, 5);
});

test('localization and accessibility changes include their targeted E2E suites plus smoke', () => {
  const localizationPlan = buildPlan({
    tier: 'affected',
    changedFiles: ['src/web/src/locale/messages.pt-BR.xlf'],
    config,
  });
  assert.equal(localizationPlan.runE2e, true);
  assert.equal(localizationPlan.e2eJobs.length, 1);
  assert.ok(localizationPlan.e2eJobs[0].specs.includes('e2e/localization'));
  assert.ok(localizationPlan.e2eJobs[0].specs.includes('e2e/accounts/sign-in.spec.ts'));

  const accessibilityPlan = buildPlan({
    tier: 'affected',
    changedFiles: ['src/web/e2e/a11y/a11y.spec.ts'],
    config,
  });
  assert.equal(accessibilityPlan.runE2e, true);
  assert.ok(accessibilityPlan.e2eJobs.length >= 1);
  assert.ok(accessibilityPlan.e2eJobs[0].specs.includes('e2e/a11y'));
  assert.ok(accessibilityPlan.e2eJobs[0].specs.includes('e2e/shell/app-shell.spec.ts'));
});

test('full tier emits 6 parallel backend jobs and configured E2E shards with derived timeouts', () => {
  const plan = buildPlan({ tier: 'full', config });

  assert.equal(plan.tier, 'full');
  assert.equal(plan.runBackend, true);
  assert.equal(plan.backendJobs.length, 6);
  for (const job of plan.backendJobs) {
    assert.ok(job.testTimeoutMinutes >= config.timeouts.minimumRunMinutes);
    assert.equal(job.timeout, job.testTimeoutMinutes + config.timeouts.backendCiOverheadMinutes);
  }

  assert.equal(plan.runE2e, true);
  assert.equal(plan.e2eJobs.length, config.e2e.shards);
  plan.e2eJobs.forEach((job, index) => {
    assert.equal(job.shard, `${index + 1}/${config.e2e.shards}`);
    assert.deepEqual(job.specs, []);
    assert.ok(job.globalTimeoutMs >= config.timeouts.minimumRunMinutes * 60_000);
    assert.equal(job.timeout, job.globalTimeoutMs / 60_000 + config.timeouts.e2eCiOverheadMinutes);
  });
});

test('timeout calculation scales from short area to large area below full serial sum', () => {
  const notesRun = computeRunTimeoutMinutes(
    config.backend.areas.notes.measuredMinutes,
    config.timeouts,
  );
  const accountsRun = computeRunTimeoutMinutes(
    config.backend.areas.accounts.measuredMinutes,
    config.timeouts,
  );
  const smokeRun = computeRunTimeoutMinutes(config.backend.smoke.measuredMinutes, config.timeouts);
  const fullSerialMeasured = Object.values(config.backend.areas).reduce(
    (sum, area) => sum + area.measuredMinutes,
    0,
  );
  const fullSerialRun = computeRunTimeoutMinutes(fullSerialMeasured, config.timeouts);

  assert.equal(smokeRun, 5);
  assert.ok(notesRun < accountsRun);
  assert.ok(accountsRun < fullSerialRun);
  assert.equal(
    computeCiTimeoutMinutes(notesRun, config.timeouts.backendCiOverheadMinutes),
    notesRun + config.timeouts.backendCiOverheadMinutes,
  );
});

test('cross-platform normalization, tier resolution, and GitHub output formatting', () => {
  assert.equal(
    normalizePath('src\\Aspiready.Core\\Features\\Notes\\Note.cs'),
    'src/Aspiready.Core/Features/Notes/Note.cs',
  );
  assert.equal(resolveCommand('npm', 'win32'), 'npm.cmd');
  assert.equal(resolveCommand('npx', 'win32'), 'npx.cmd');
  assert.equal(resolveCommand('npm', 'linux'), 'npm');
  assert.equal(resolveCommand('dotnet', 'win32'), 'dotnet');

  assert.equal(resolveTier('auto', { GITHUB_REF: 'refs/tags/v1.0.0' }), 'full');
  assert.equal(resolveTier('auto', { GITHUB_EVENT_NAME: 'workflow_dispatch' }), 'full');
  assert.equal(resolveTier('auto', { GITHUB_EVENT_NAME: 'schedule' }), 'full');
  assert.equal(
    resolveTier('auto', {
      GITHUB_REF: 'refs/heads/main',
      GITHUB_EVENT_NAME: 'push',
    }),
    'affected',
  );
  assert.equal(resolveTier('affected', { GITHUB_REF: 'refs/tags/v1.0.0' }), 'affected');

  const plan = buildPlan({
    tier: 'affected',
    changedFiles: ['src\\Aspiready.Core\\Features\\Notes\\Note.cs'],
    config,
  });
  const output = formatGitHubOutputs(plan);
  assert.match(output, /^tier=affected$/m);
  assert.match(output, /^run_backend=true$/m);
  assert.match(output, /^run_e2e=true$/m);
  assert.match(output, /^backend_matrix=\{"include":\[/m);
  assert.match(output, /^e2e_matrix=\{"include":\[/m);
});

test('invalid --base fails closed instead of silently returning empty changed files', () => {
  assert.throws(
    () =>
      resolveChangedFiles({
        repositoryRoot,
        base: 'deadbeefdeadbeefdeadbeefdeadbeefdeadbeef',
        head: 'HEAD',
        env: { CI: 'true' },
      }),
    /Base git ref does not exist/,
  );

  assert.throws(
    () =>
      resolveChangedFiles({
        repositoryRoot,
        base: 'HEAD',
        head: 'deadbeefdeadbeefdeadbeefdeadbeefdeadbeef',
        env: { CI: 'true' },
      }),
    /Failed to diff git range/,
  );
});

test('CI workflow_dispatch tier=affected on main diffs HEAD~1..HEAD and falls back to full layer when shallow', () => {
  const temporaryRepository = createTemporaryGitRepository();

  try {
    writeFileSync(join(temporaryRepository, 'README.md'), 'initial\n', 'utf8');
    runGitChecked(temporaryRepository, ['add', 'README.md']);
    runGitChecked(temporaryRepository, ['commit', '-m', 'Initial commit']);

    const initialMainSha = runGitChecked(temporaryRepository, ['rev-parse', 'HEAD']);
    runGitChecked(temporaryRepository, ['update-ref', 'refs/remotes/origin/main', initialMainSha]);

    const initialResult = resolveChangedFiles({
      repositoryRoot: temporaryRepository,
      env: {
        CI: 'true',
        GITHUB_ACTIONS: 'true',
        GITHUB_EVENT_NAME: 'workflow_dispatch',
        GITHUB_REF: 'refs/heads/main',
      },
    });
    assert.deepEqual(initialResult, { changedFiles: [], forceFullLayer: true });

    const invalidatedPushInitialResult = resolveChangedFiles({
      repositoryRoot: temporaryRepository,
      base: 'deadbeefdeadbeefdeadbeefdeadbeefdeadbeef',
      head: 'HEAD',
      env: {
        CI: 'true',
        GITHUB_ACTIONS: 'true',
        GITHUB_EVENT_NAME: 'push',
      },
    });
    assert.deepEqual(invalidatedPushInitialResult, {
      changedFiles: [],
      forceFullLayer: true,
    });

    mkdirSync(join(temporaryRepository, 'src/Aspiready.Core/Features/Notes'), {
      recursive: true,
    });
    writeFileSync(
      join(temporaryRepository, 'src/Aspiready.Core/Features/Notes/Note.cs'),
      'class Note {}\n',
      'utf8',
    );
    runGitChecked(temporaryRepository, ['add', '.']);
    runGitChecked(temporaryRepository, ['commit', '-m', 'Add note model']);

    const updatedMainSha = runGitChecked(temporaryRepository, ['rev-parse', 'HEAD']);
    runGitChecked(temporaryRepository, ['update-ref', 'refs/remotes/origin/main', updatedMainSha]);

    const dispatchResult = resolveChangedFiles({
      repositoryRoot: temporaryRepository,
      env: {
        CI: 'true',
        GITHUB_ACTIONS: 'true',
        GITHUB_EVENT_NAME: 'workflow_dispatch',
        GITHUB_REF: 'refs/heads/main',
      },
    });
    assert.deepEqual(dispatchResult, {
      changedFiles: ['src/Aspiready.Core/Features/Notes/Note.cs'],
      forceFullLayer: false,
    });

    const invalidatedPushFallbackResult = resolveChangedFiles({
      repositoryRoot: temporaryRepository,
      base: 'deadbeefdeadbeefdeadbeefdeadbeefdeadbeef',
      head: 'HEAD',
      env: {
        CI: 'true',
        GITHUB_ACTIONS: 'true',
        GITHUB_EVENT_NAME: 'push',
      },
    });
    assert.deepEqual(invalidatedPushFallbackResult, {
      changedFiles: ['src/Aspiready.Core/Features/Notes/Note.cs'],
      forceFullLayer: false,
    });
  } finally {
    rmSync(temporaryRepository, { recursive: true, force: true });
  }
});

test('forceFullLayer expands affected plan to all 6 backend areas and configured E2E shards', () => {
  const plan = buildPlan({
    tier: 'affected',
    changedFiles: [],
    forceFullLayer: true,
    config,
  });

  assert.equal(plan.tier, 'affected');
  assert.equal(plan.runBackend, true);
  assert.equal(plan.backendJobs.length, 6);
  assert.deepEqual(
    plan.backendJobs.map((job) => job.id),
    Object.keys(config.backend.areas),
  );
  assert.equal(plan.runE2e, true);
  assert.equal(plan.e2eJobs.length, config.e2e.shards);
});

test('parseArgs parses options strictly and rejects unknown or incomplete options', () => {
  const parsed = parseArgs([
    'plan',
    '--tier',
    'affected',
    '--files',
    'a.cs',
    '--files',
    'b.cs',
    '--visual',
    '--dry-run',
  ]);
  assert.equal(parsed.command, 'plan');
  assert.equal(parsed.tier, 'affected');
  assert.deepEqual(parsed.files, ['a.cs', 'b.cs']);
  assert.equal(parsed.visual, true);
  assert.equal(parsed.dryRun, true);

  assert.throws(() => parseArgs(['plan', '--unknown']));
  assert.throws(() => parseArgs(['plan', '--base']));
  assert.throws(() => parseArgs(['plan', '--base', '--head', 'HEAD']));
  assert.throws(() => parseArgs(['plan', 'extra-command']));
});

test('mjs scripts contain zero code comments', () => {
  const commentPattern = new RegExp('(?:^|\\s)(?:' + '/' + '/|' + '/' + '\\*)', 'm');
  const files = [
    'scripts/test-tiers.mjs',
    'scripts/test-tiers.test.mjs',
    'scripts/verify-backup.mjs',
    'src/web/scripts/sync-brand.mjs',
  ];
  if (existsSync(resolve(repositoryRoot, 'scripts/verify-rename.mjs'))) {
    files.push('scripts/verify-rename.mjs');
  }
  for (const file of files) {
    const content = readFileSync(resolve(repositoryRoot, file), 'utf8');
    assert.equal(commentPattern.test(content), false, `Found comment in ${file}`);
  }
});
