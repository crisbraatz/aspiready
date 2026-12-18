import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import {
  cpSync,
  existsSync,
  mkdtempSync,
  readdirSync,
  readFileSync,
  rmSync,
  statSync,
  writeFileSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, extname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');

const skippedCopyNames = new Set([
  '.git',
  'node_modules',
  'bin',
  'obj',
  'dist',
  '.angular',
  '.brand',
  'TestResults',
  '.vs',
  '.idea',
  'playwright-report',
  'blob-report',
  'test-results',
]);

const binaryExtensions = new Set([
  '.png',
  '.jpg',
  '.jpeg',
  '.webp',
  '.gif',
  '.ico',
  '.woff',
  '.woff2',
  '.ttf',
  '.eot',
  '.pdf',
  '.zip',
  '.gz',
  '.tar',
  '.dll',
  '.exe',
  '.pdb',
]);

function logStep(message) {
  console.log(`[verify-rename] ${message}`);
}

function runCommand(command, args, workingDirectory) {
  const result = spawnSync(command, args, {
    cwd: workingDirectory,
    encoding: 'utf8',
    env: {
      ...process.env,
      NG_CLI_ANALYTICS: 'false',
    },
    stdio: ['ignore', 'pipe', 'pipe'],
  });

  if (result.error) {
    throw result.error;
  }

  return result;
}

function createIsolatedCopy(prefix, includeNodeModules) {
  const targetDirectory = mkdtempSync(join(tmpdir(), prefix));

  cpSync(repositoryRoot, targetDirectory, {
    recursive: true,
    filter: (sourcePath) => {
      if (sourcePath === repositoryRoot) {
        return true;
      }

      const name = basename(sourcePath);
      return !skippedCopyNames.has(name);
    },
  });

  if (includeNodeModules) {
    const sourceNodeModules = join(repositoryRoot, 'src', 'web', 'node_modules');
    assert.equal(existsSync(sourceNodeModules), true, 'Expected src/web/node_modules to be installed before running verify-rename.mjs');
    cpSync(sourceNodeModules, join(targetDirectory, 'src', 'web', 'node_modules'), {
      recursive: true,
    });
  }

  const gitInit = runCommand('git', ['init', '-b', 'main'], targetDirectory);
  assert.equal(gitInit.status, 0, `git init failed: ${gitInit.stderr || gitInit.stdout}`);
  const gitEmail = runCommand('git', ['config', 'user.email', 'test@example.test'], targetDirectory);
  assert.equal(gitEmail.status, 0, `git config user.email failed: ${gitEmail.stderr || gitEmail.stdout}`);
  const gitName = runCommand('git', ['config', 'user.name', 'Verify Rename'], targetDirectory);
  assert.equal(gitName.status, 0, `git config user.name failed: ${gitName.stderr || gitName.stdout}`);
  const gitCommit = runCommand('git', ['commit', '--allow-empty', '-m', 'Initial template commit'], targetDirectory);
  assert.equal(gitCommit.status, 0, `git commit failed: ${gitCommit.stderr || gitCommit.stdout}`);

  return targetDirectory;
}

function findStrayMatches(rootDirectory, relativeRoots, forbiddenPattern) {
  const hits = [];

  function walk(currentDirectory) {
    for (const entry of readdirSync(currentDirectory, { withFileTypes: true })) {
      if (skippedCopyNames.has(entry.name)) {
        continue;
      }

      const fullPath = join(currentDirectory, entry.name);
      if (entry.isDirectory()) {
        walk(fullPath);
        continue;
      }

      if (binaryExtensions.has(extname(entry.name).toLowerCase())) {
        continue;
      }

      const content = readFileSync(fullPath, 'utf8');
      if (forbiddenPattern.test(content)) {
        hits.push(fullPath.slice(rootDirectory.length + 1));
      }
    }
  }

  for (const relativeRoot of relativeRoots) {
    const fullRoot = join(rootDirectory, relativeRoot);
    if (existsSync(fullRoot)) {
      walk(fullRoot);
    }
  }

  return hits;
}

function verifyInvalidInputPreservesScript() {
  logStep('Verifying invalid product name fails fast without deleting rename.cs');
  const copy = createIsolatedCopy('aspiready-rename-invalid-', false);

  try {
    const result = runCommand('dotnet', ['run', 'rename.cs', '123 Invalid'], copy);
    assert.notEqual(result.status, 0, 'Expected invalid product name to exit non-zero');
    assert.match(result.stderr, /ASCII letter/i);
    assert.equal(existsSync(join(copy, 'rename.cs')), true);
    assert.equal(existsSync(join(copy, 'scripts', 'verify-rename.mjs')), true);
    assert.equal(existsSync(join(copy, 'Aspiready.slnx')), true);
  } finally {
    rmSync(copy, { recursive: true, force: true });
  }
}

function verifyFailurePreservesScript() {
  logStep('Verifying build failure preserves rename.cs, README section, and CI check');
  const copy = createIsolatedCopy('aspiready-rename-failure-', false);

  try {
    const brokenFile = join(copy, 'src', 'Aspiready.Core', 'Common', 'Branding', 'ProductIdentity.cs');
    writeFileSync(brokenFile, 'this is intentionally invalid C# syntax', 'utf8');

    const result = runCommand('dotnet', ['run', 'rename.cs', 'Broken App'], copy);
    assert.notEqual(result.status, 0, 'Expected rename to fail when build fails');
    const combinedOutput = `${result.stdout}\n${result.stderr}`;
    assert.match(combinedOutput, /Rename failed:/);
    assert.match(combinedOutput, /preserved/i);
    assert.equal(existsSync(join(copy, 'rename.cs')), true);
    assert.equal(existsSync(join(copy, 'scripts', 'verify-rename.mjs')), true);

    const readme = readFileSync(join(copy, 'README.md'), 'utf8');
    assert.equal(readme.includes('rename-script:start'), true);

    const ciWorkflow = readFileSync(join(copy, '.github', 'workflows', 'ci.yml'), 'utf8');
    assert.equal(ciWorkflow.includes('rename-check:start'), true);
  } finally {
    rmSync(copy, { recursive: true, force: true });
  }
}

function verifyEndToEndRename() {
  logStep('Copying repository to isolated temporary directory');
  const copy = createIsolatedCopy('aspiready-rename-e2e-', true);

  try {
    logStep('Running dotnet run rename.cs "Acme Portal"');
    const renameResult = runCommand('dotnet', ['run', 'rename.cs', 'Acme Portal'], copy);
    assert.equal(
      renameResult.status,
      0,
      `rename.cs failed (exit ${renameResult.status}):\nSTDOUT:\n${renameResult.stdout}\nSTDERR:\n${renameResult.stderr}`,
    );

    logStep('Verifying self-cleanup of rename.cs, README section, and CI check');
    assert.equal(existsSync(join(copy, 'rename.cs')), false);
    assert.equal(existsSync(join(copy, 'scripts', 'verify-rename.mjs')), false);

    const readme = readFileSync(join(copy, 'README.md'), 'utf8');
    assert.equal(readme.includes('alt="Acme Portal"'), true);
    assert.equal(readme.includes('brand/acme-portal-logo-light.svg'), true);
    assert.equal(readme.includes('brand/acme-portal-logo-dark.svg'), true);
    assert.equal(readme.includes('rename-script:start'), false);
    assert.equal(readme.includes('rename-script:end'), false);

    const ciWorkflow = readFileSync(join(copy, '.github', 'workflows', 'ci.yml'), 'utf8');
    assert.equal(ciWorkflow.includes('rename-check:start'), false);
    assert.equal(ciWorkflow.includes('verify-rename.mjs'), false);
    assert.equal(ciWorkflow.includes(', rename, '), false);
    assert.equal(ciWorkflow.includes("github.repository == 'crisbraatz/aspiready-b2b'"), true);

    logStep('Verifying renamed solution, projects, OpenAPI, brand assets, and backup script');
    assert.equal(existsSync(join(copy, 'Aspiready.slnx')), false);
    assert.equal(existsSync(join(copy, 'AcmePortal.slnx')), true);
    for (const suffix of ['Api', 'Core', 'Worker', 'AppHost']) {
      assert.equal(existsSync(join(copy, 'src', `Aspiready.${suffix}`)), false);
      assert.equal(existsSync(join(copy, 'src', `AcmePortal.${suffix}`, `AcmePortal.${suffix}.csproj`)), true);
    }
    assert.equal(existsSync(join(copy, 'tests', 'Aspiready.Tests')), false);
    assert.equal(existsSync(join(copy, 'tests', 'AcmePortal.Tests', 'AcmePortal.Tests.csproj')), true);

    assert.equal(existsSync(join(copy, 'src', 'AcmePortal.Api', 'openapi', 'Aspiready.Api.json')), false);
    assert.equal(existsSync(join(copy, 'src', 'AcmePortal.Api', 'openapi', 'AcmePortal.Api.json')), true);

    const productJson = JSON.parse(readFileSync(join(copy, 'product.json'), 'utf8'));
    assert.equal(productJson.name, 'Acme Portal');
    assert.equal(existsSync(join(copy, 'brand', 'acme-portal-logo-light.svg')), true);
    assert.equal(existsSync(join(copy, 'brand', 'acme-portal-logo-dark.svg')), true);
    assert.equal(existsSync(join(copy, 'brand', 'aspiready-logo-light.svg')), false);

    const indexHtml = readFileSync(join(copy, 'src', 'web', 'src', 'index.html'), 'utf8');
    assert.equal(indexHtml.includes('<title>Acme Portal</title>'), true);

    const backupScriptPath = join(copy, 'src', 'backup', 'scripts', 'acme-portal-backup');
    assert.equal(existsSync(backupScriptPath), true);
    assert.equal(existsSync(join(copy, 'src', 'backup', 'scripts', 'aspiready-backup')), false);
    const backupScriptContent = readFileSync(backupScriptPath, 'utf8');
    assert.equal(backupScriptContent.includes('$acme_portal_restore_'), true);

    if (process.platform !== 'win32') {
      assert.notEqual(statSync(backupScriptPath).mode & 0o111, 0, 'Expected backup script to remain executable');
      const bashCheck = runCommand('bash', ['-n', backupScriptPath], copy);
      assert.equal(bashCheck.status, 0, `bash -n failed: ${bashCheck.stderr}`);
    }

    logStep('Verifying locked-mode NuGet restore after rename');
    const lockedRestore = runCommand('dotnet', ['restore', 'AcmePortal.slnx', '--locked-mode'], copy);
    assert.equal(lockedRestore.status, 0, `locked restore failed: ${lockedRestore.stderr || lockedRestore.stdout}`);

    logStep('Verifying zero stray template identifiers in src, tests, and scripts');
    const strayHits = findStrayMatches(copy, ['src', 'tests', 'scripts'], /aspiready/i);
    assert.deepEqual(strayHits, [], `Found stray template references after rename: ${strayHits.join(', ')}`);

    const originalLicense = readFileSync(join(repositoryRoot, 'LICENSE'), 'utf8');
    const copiedLicense = readFileSync(join(copy, 'LICENSE'), 'utf8');
    assert.equal(copiedLicense, originalLicense);

    logStep('All rename script verifications passed');
  } finally {
    rmSync(copy, { recursive: true, force: true });
  }
}

verifyInvalidInputPreservesScript();
verifyFailurePreservesScript();
verifyEndToEndRename();
