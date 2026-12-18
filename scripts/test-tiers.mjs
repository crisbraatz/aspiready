import { appendFileSync, existsSync, mkdirSync, readFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { dirname, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { parseArgs as parseNodeArguments } from 'node:util';

const defaultRepositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const defaultConfigPath = resolve(defaultRepositoryRoot, 'scripts/test-tiers.config.json');

export function normalizePath(filePath) {
  return String(filePath).replaceAll('\\', '/').replace(/^\.\//, '').replace(/\/+$/, '');
}

export function globToRegExp(pattern) {
  const normalized = normalizePath(pattern);
  let regex = '^';
  let index = 0;

  while (index < normalized.length) {
    if (normalized.startsWith('**/', index)) {
      regex += '(?:.+/)?';
      index += 3;
    } else if (normalized.startsWith('/**', index) && index + 3 === normalized.length) {
      regex += '/.+';
      index += 3;
    } else if (normalized.startsWith('**', index)) {
      regex += '.*';
      index += 2;
    } else if (normalized[index] === '*') {
      regex += '[^/]*';
      index += 1;
    } else if (normalized[index] === '?') {
      regex += '[^/]';
      index += 1;
    } else {
      regex += normalized[index].replace(/[.+^${}()|[\]\\]/g, '\\$&');
      index += 1;
    }
  }

  regex += '$';
  return new RegExp(regex);
}

export function matchesGlob(filePath, pattern) {
  return globToRegExp(pattern).test(normalizePath(filePath));
}

export function matchesAnyGlob(filePath, patterns) {
  const normalized = normalizePath(filePath);
  return patterns.some((pattern) => globToRegExp(pattern).test(normalized));
}

export function loadConfig(configPath = defaultConfigPath) {
  const rawContent = readFileSync(configPath, 'utf8');
  return JSON.parse(rawContent);
}

export function computeRunTimeoutMinutes(measuredMinutes, timeouts) {
  return Math.max(
    timeouts.minimumRunMinutes,
    Math.ceil(measuredMinutes * timeouts.safetyMultiplier),
  );
}

export function computeCiTimeoutMinutes(runTimeoutMinutes, overheadMinutes) {
  return runTimeoutMinutes + overheadMinutes;
}

function computeFastTimeouts(config) {
  const backendUnitTestMinutes = computeRunTimeoutMinutes(
    config.timeouts.fast.backendUnitMeasuredMinutes,
    config.timeouts,
  );
  const backendCiMinutes = computeCiTimeoutMinutes(
    backendUnitTestMinutes,
    config.timeouts.fast.backendCiOverheadMinutes,
  );
  const frontendRunMinutes = computeRunTimeoutMinutes(
    config.timeouts.fast.frontendMeasuredMinutes,
    config.timeouts,
  );
  const frontendCiMinutes = computeCiTimeoutMinutes(
    frontendRunMinutes,
    config.timeouts.fast.frontendCiOverheadMinutes,
  );

  return {
    backendUnitTestMinutes,
    backendCiMinutes,
    frontendCiMinutes,
  };
}

export function resolveTier(requestedTier = 'auto', env = process.env) {
  if (requestedTier === 'full' || requestedTier === 'affected') {
    return requestedTier;
  }

  if (requestedTier !== 'auto' && requestedTier !== undefined) {
    throw new Error(`Unsupported tier: ${requestedTier}`);
  }

  const gitReference = env.GITHUB_REF ?? '';

  if (
    gitReference.startsWith('refs/tags/v') ||
    env.GITHUB_EVENT_NAME === 'workflow_dispatch' ||
    env.GITHUB_EVENT_NAME === 'schedule'
  ) {
    return 'full';
  }

  return 'affected';
}

export function resolveCommand(tool, platform = process.platform) {
  if (platform === 'win32' && (tool === 'npm' || tool === 'npx')) {
    return `${tool}.cmd`;
  }

  return tool;
}

function runGit(repositoryRoot, gitArguments) {
  return spawnSync('git', gitArguments, {
    cwd: repositoryRoot,
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'pipe'],
  });
}

function resolveGitCommit(repositoryRoot, reference) {
  const result = runGit(repositoryRoot, [
    'rev-parse',
    '--verify',
    '--quiet',
    `${reference}^{commit}`,
  ]);
  return result.status === 0 ? result.stdout.trim() : null;
}

function gitRefExists(repositoryRoot, reference) {
  return resolveGitCommit(repositoryRoot, reference) !== null;
}

function gitDiffRange(repositoryRoot, base, head) {
  const mergeBaseResult = runGit(repositoryRoot, ['merge-base', base, head]);
  const diffBase =
    mergeBaseResult.status === 0 && mergeBaseResult.stdout.trim()
      ? mergeBaseResult.stdout.trim()
      : base;
  const diffResult = runGit(repositoryRoot, ['diff', '--name-only', diffBase, head]);

  if (diffResult.error) {
    throw diffResult.error;
  }

  if (diffResult.status !== 0) {
    const stderr = diffResult.stderr ? diffResult.stderr.trim() : '';
    throw new Error(
      `Failed to diff git range ${diffBase}..${head} (base ${base}): ${stderr || `exit code ${diffResult.status}`}`,
    );
  }

  return diffResult.stdout.split(/\r?\n/).filter(Boolean);
}

function gitWorkingTreeChanges(repositoryRoot) {
  const changed = [];

  for (const gitArguments of [
    ['diff', '--name-only'],
    ['diff', '--cached', '--name-only'],
    ['ls-files', '--others', '--exclude-standard'],
  ]) {
    const result = runGit(repositoryRoot, gitArguments);
    if (result.status === 0) {
      changed.push(...result.stdout.split(/\r?\n/).filter(Boolean));
    }
  }

  return changed;
}

function resolveCommittedDiff({ repositoryRoot, base, headReference, isCi, env }) {
  if (base) {
    if (!gitRefExists(repositoryRoot, base)) {
      if (isCi && env.GITHUB_EVENT_NAME === 'push') {
        const parentReference = `${headReference}~1`;

        if (gitRefExists(repositoryRoot, parentReference)) {
          return {
            changedFiles: gitDiffRange(repositoryRoot, parentReference, headReference),
            forceFullLayer: false,
          };
        }

        return { changedFiles: [], forceFullLayer: true };
      }

      throw new Error(`Base git ref does not exist: ${base}`);
    }

    return {
      changedFiles: gitDiffRange(repositoryRoot, base, headReference),
      forceFullLayer: false,
    };
  }

  if (env.GITHUB_BASE_REF) {
    const remoteBase = `origin/${env.GITHUB_BASE_REF}`;
    const baseReference = gitRefExists(repositoryRoot, remoteBase)
      ? remoteBase
      : env.GITHUB_BASE_REF;

    if (!gitRefExists(repositoryRoot, baseReference)) {
      throw new Error(`GitHub base ref does not exist: ${baseReference}`);
    }

    return {
      changedFiles: gitDiffRange(repositoryRoot, baseReference, headReference),
      forceFullLayer: false,
    };
  }

  if (
    env.GITHUB_EVENT_NAME === 'push' &&
    env.GITHUB_EVENT_PATH &&
    existsSync(env.GITHUB_EVENT_PATH)
  ) {
    const payload = JSON.parse(readFileSync(env.GITHUB_EVENT_PATH, 'utf8'));
    const beforeCommit = payload.before ?? '';

    if (beforeCommit && !/^0+$/.test(beforeCommit) && gitRefExists(repositoryRoot, beforeCommit)) {
      return {
        changedFiles: gitDiffRange(repositoryRoot, beforeCommit, headReference),
        forceFullLayer: false,
      };
    }

    const parentReference = `${headReference}~1`;

    if (gitRefExists(repositoryRoot, parentReference)) {
      return {
        changedFiles: gitDiffRange(repositoryRoot, parentReference, headReference),
        forceFullLayer: false,
      };
    }

    return { changedFiles: [], forceFullLayer: true };
  }

  const headCommit = resolveGitCommit(repositoryRoot, headReference);

  if (!headCommit) {
    throw new Error(`Head git ref does not exist: ${headReference}`);
  }

  const candidateBase = ['origin/main', 'main'].find((reference) =>
    gitRefExists(repositoryRoot, reference),
  );

  if (candidateBase && resolveGitCommit(repositoryRoot, candidateBase) !== headCommit) {
    return {
      changedFiles: gitDiffRange(repositoryRoot, candidateBase, headReference),
      forceFullLayer: false,
    };
  }

  const parentReference = `${headReference}~1`;

  if (gitRefExists(repositoryRoot, parentReference)) {
    return {
      changedFiles: gitDiffRange(repositoryRoot, parentReference, headReference),
      forceFullLayer: false,
    };
  }

  return { changedFiles: [], forceFullLayer: isCi };
}

export function resolveChangedFiles({
  repositoryRoot = defaultRepositoryRoot,
  base,
  head,
  files = [],
  env = process.env,
} = {}) {
  if (files.length > 0) {
    const parsedFiles = files
      .flatMap((entry) => String(entry).split(','))
      .map((entry) => normalizePath(entry.trim()))
      .filter(Boolean);

    return {
      changedFiles: [...new Set(parsedFiles)],
      forceFullLayer: false,
    };
  }

  const isCi = Boolean(env.CI || env.GITHUB_ACTIONS);
  const headReference = head ?? 'HEAD';
  const committedResult = resolveCommittedDiff({
    repositoryRoot,
    base,
    headReference,
    isCi,
    env,
  });
  const collected = [...committedResult.changedFiles];

  if (!head && !isCi) {
    collected.push(...gitWorkingTreeChanges(repositoryRoot));
  }

  return {
    changedFiles: [...new Set(collected.map(normalizePath).filter(Boolean))],
    forceFullLayer: committedResult.forceFullLayer,
  };
}

export function buildBackendFilter(namespaces, smokeClasses) {
  const clauses = [
    ...namespaces.map((namespacePrefix) => `FullyQualifiedName~${namespacePrefix}`),
    ...smokeClasses.map((className) => `FullyQualifiedName~${className}.`),
  ];
  const uniqueClauses = [...new Set(clauses)];

  return `Category=Integration&(${uniqueClauses.join('|')})`;
}

function computeProportionalMinutes(remainingCount, totalCount, measuredMinutes) {
  if (remainingCount === 0) {
    return 0;
  }

  return Math.max(1, Math.ceil((measuredMinutes * remainingCount) / totalCount));
}

function createBackendJob(config, { id, name, areas, smokeClasses, measuredMinutes }) {
  const namespaces = areas.flatMap((areaId) => config.backend.areas[areaId].namespaces);
  const testTimeoutMinutes = computeRunTimeoutMinutes(measuredMinutes, config.timeouts);
  const timeout = computeCiTimeoutMinutes(
    testTimeoutMinutes,
    config.timeouts.backendCiOverheadMinutes,
  );

  return {
    id,
    name,
    filter: buildBackendFilter(namespaces, smokeClasses),
    areas,
    smokeClasses,
    measuredMinutes,
    testTimeoutMinutes,
    timeout,
  };
}

function createE2eJob(config, { id, name, specs, shard, visual, measuredMinutes }) {
  const runMinutes = computeRunTimeoutMinutes(measuredMinutes, config.timeouts);
  const timeout = computeCiTimeoutMinutes(runMinutes, config.timeouts.e2eCiOverheadMinutes);

  return {
    id,
    name,
    specs,
    shard,
    visual: Boolean(visual),
    measuredMinutes,
    globalTimeoutMs: runMinutes * 60_000,
    timeout,
  };
}

function createShardedE2eJobs(
  config,
  { prefix, labelPrefix, specs, shardCount, totalMeasuredMinutes, visual },
) {
  const perShardMinutes = Math.ceil(totalMeasuredMinutes / shardCount);

  return Array.from({ length: shardCount }, (_unused, offset) => {
    const shardIndex = offset + 1;

    return createE2eJob(config, {
      id: `${prefix}-${shardIndex}`,
      name: `${labelPrefix} ${shardIndex}/${shardCount}`,
      specs,
      shard: `${shardIndex}/${shardCount}`,
      visual,
      measuredMinutes: perShardMinutes,
    });
  });
}

function resolveAffectedSelection(normalizedFiles, config, { visual, forceFullLayer }) {
  if (forceFullLayer) {
    return {
      runBackend: true,
      backendAll: true,
      selectedBackendAreas: new Set(),
      runE2e: true,
      e2eAll: true,
      selectedE2eAreas: new Set(),
      visual: Boolean(visual),
    };
  }

  const nonDocsFiles = normalizedFiles.filter(
    (file) => !matchesAnyGlob(file, config.docsOnlyPatterns),
  );

  if (nonDocsFiles.length === 0) {
    return {
      runBackend: false,
      backendAll: false,
      selectedBackendAreas: new Set(),
      runE2e: Boolean(visual),
      e2eAll: Boolean(visual),
      selectedE2eAreas: new Set(),
      visual: Boolean(visual),
    };
  }

  let backendAll = false;
  let e2eAll = Boolean(visual);
  const selectedBackendAreas = new Set();
  const selectedE2eAreas = new Set();

  for (const file of nonDocsFiles) {
    let matched = false;

    if (matchesAnyGlob(file, config.backend.sharedTriggers)) {
      backendAll = true;
      matched = true;
    }

    const backendRule = config.backend.areaPathRules.find((rule) =>
      matchesAnyGlob(file, rule.patterns),
    );
    if (backendRule) {
      for (const area of backendRule.backend) {
        selectedBackendAreas.add(area);
      }
      for (const area of backendRule.e2e) {
        selectedE2eAreas.add(area);
      }
      matched = true;
    }

    if (matchesAnyGlob(file, config.e2e.sharedTriggers)) {
      e2eAll = true;
      matched = true;
    }

    if (matchesAnyGlob(file, config.e2e.localizationTriggers)) {
      selectedE2eAreas.add('localization');
      matched = true;
    }

    if (matchesAnyGlob(file, config.e2e.a11yTriggers)) {
      selectedE2eAreas.add('a11y');
      matched = true;
    }

    const e2eRule = config.e2e.areaPathRules.find((rule) => matchesAnyGlob(file, rule.patterns));
    if (e2eRule) {
      for (const area of e2eRule.e2e) {
        selectedE2eAreas.add(area);
      }
      matched = true;
    }

    if (matchesAnyGlob(file, config.stackAndCiTriggers)) {
      matched = true;
    }

    if (!matched) {
      if (file.startsWith('src/web/')) {
        e2eAll = true;
      } else if (file.startsWith('src/Aspiready.') || file.startsWith('tests/Aspiready.Tests/')) {
        backendAll = true;
      }
    }
  }

  return {
    runBackend: true,
    backendAll,
    selectedBackendAreas,
    runE2e: true,
    e2eAll,
    selectedE2eAreas,
    visual: Boolean(visual),
  };
}

function buildBackendJobs(config, selection) {
  if (!selection.runBackend) {
    return [];
  }

  const allAreas = Object.entries(config.backend.areas);

  if (selection.backendAll) {
    return allAreas.map(([id, area]) =>
      createBackendJob(config, {
        id,
        name: id,
        areas: [id],
        smokeClasses: [],
        measuredMinutes: area.measuredMinutes,
      }),
    );
  }

  const selectedEntries = allAreas.filter(([id]) => selection.selectedBackendAreas.has(id));
  const coveredNamespaces = selectedEntries.flatMap(([, area]) => area.namespaces);
  const remainingSmoke = config.backend.smoke.classes.filter(
    (className) =>
      !coveredNamespaces.some((namespacePrefix) => className.startsWith(namespacePrefix)),
  );

  if (selectedEntries.length === 0) {
    return [
      createBackendJob(config, {
        id: 'smoke',
        name: 'smoke',
        areas: [],
        smokeClasses: remainingSmoke,
        measuredMinutes: config.backend.smoke.measuredMinutes,
      }),
    ];
  }

  let smallestIndex = 0;

  for (let index = 1; index < selectedEntries.length; index++) {
    if (
      selectedEntries[index][1].measuredMinutes < selectedEntries[smallestIndex][1].measuredMinutes
    ) {
      smallestIndex = index;
    }
  }

  const smokeExtraMinutes = computeProportionalMinutes(
    remainingSmoke.length,
    config.backend.smoke.classes.length,
    config.backend.smoke.measuredMinutes,
  );

  return selectedEntries.map(([id, area], index) => {
    const jobSmoke = index === smallestIndex ? remainingSmoke : [];
    const measuredMinutes =
      area.measuredMinutes + (index === smallestIndex ? smokeExtraMinutes : 0);

    return createBackendJob(config, {
      id,
      name: jobSmoke.length > 0 ? `${id}+smoke` : id,
      areas: [id],
      smokeClasses: jobSmoke,
      measuredMinutes,
    });
  });
}

function buildE2eJobs(config, selection) {
  if (!selection.runE2e) {
    return [];
  }

  if (selection.e2eAll) {
    const totalMeasuredMinutes = selection.visual
      ? config.e2e.visualMeasuredMinutes
      : config.e2e.fullMeasuredMinutes;

    return createShardedE2eJobs(config, {
      prefix: 'shard',
      labelPrefix: 'shard',
      specs: [],
      shardCount: config.e2e.shards,
      totalMeasuredMinutes,
      visual: selection.visual,
    });
  }

  const selectedEntries = Object.entries(config.e2e.areas).filter(([id]) =>
    selection.selectedE2eAreas.has(id),
  );
  const areaSpecs = [...new Set(selectedEntries.flatMap(([, area]) => area.specs))];
  const remainingSmokeSpecs = config.e2e.smoke.specs.filter(
    (smokeSpec) =>
      !areaSpecs.some((areaSpec) => smokeSpec === areaSpec || smokeSpec.startsWith(`${areaSpec}/`)),
  );
  const specs = [...new Set([...remainingSmokeSpecs, ...areaSpecs])];
  const areaMinutes = selectedEntries.reduce((sum, [, area]) => sum + area.measuredMinutes, 0);
  const smokeMinutes = computeProportionalMinutes(
    remainingSmokeSpecs.length,
    config.e2e.smoke.specs.length,
    config.e2e.smoke.measuredMinutes,
  );
  const totalMeasuredMinutes = areaMinutes + smokeMinutes;
  const label =
    selectedEntries.length === 0
      ? 'smoke'
      : `${selectedEntries.map(([id]) => id).join('+')}${remainingSmokeSpecs.length > 0 ? '+smoke' : ''}`;

  if (totalMeasuredMinutes <= config.timeouts.e2eTargetShardMinutes) {
    return [
      createE2eJob(config, {
        id: 'affected',
        name: label,
        specs,
        shard: '',
        visual: false,
        measuredMinutes: totalMeasuredMinutes,
      }),
    ];
  }

  const shardCount = Math.min(
    config.e2e.shards,
    Math.ceil(totalMeasuredMinutes / config.timeouts.e2eTargetShardMinutes),
  );

  return createShardedE2eJobs(config, {
    prefix: 'affected',
    labelPrefix: label,
    specs,
    shardCount,
    totalMeasuredMinutes,
    visual: false,
  });
}

export function buildPlan({
  tier = 'auto',
  changedFiles = [],
  forceFullLayer = false,
  visual = false,
  config = loadConfig(),
  env = process.env,
} = {}) {
  const resolvedTier = resolveTier(tier, env);
  const normalizedFiles = [...new Set(changedFiles.map(normalizePath).filter(Boolean))];
  const fastTimeouts = computeFastTimeouts(config);
  const selection = resolveAffectedSelection(normalizedFiles, config, {
    visual,
    forceFullLayer: Boolean(forceFullLayer) || resolvedTier === 'full',
  });
  const backendJobs = buildBackendJobs(config, selection);
  const e2eJobs = buildE2eJobs(config, selection);

  return {
    tier: resolvedTier,
    visual: Boolean(visual),
    changedFiles: normalizedFiles,
    runBackend: selection.runBackend,
    backendJobs,
    runE2e: selection.runE2e,
    e2eJobs,
    fastTimeouts,
  };
}

export function formatGitHubOutputs(plan) {
  const lines = [
    `tier=${plan.tier}`,
    `run_backend=${String(plan.runBackend)}`,
    `backend_matrix=${JSON.stringify({ include: plan.backendJobs })}`,
    `run_e2e=${String(plan.runE2e)}`,
    `e2e_matrix=${JSON.stringify({ include: plan.e2eJobs })}`,
    `run_visual=${String(plan.visual)}`,
    `backend_fast_timeout=${String(plan.fastTimeouts.backendCiMinutes)}`,
    `backend_unit_timeout=${String(plan.fastTimeouts.backendUnitTestMinutes)}`,
    `frontend_timeout=${String(plan.fastTimeouts.frontendCiMinutes)}`,
  ];

  return `${lines.join('\n')}\n`;
}

export function parseArgs(argv) {
  const { values, positionals } = parseNodeArguments({
    args: argv,
    strict: true,
    allowPositionals: true,
    options: {
      tier: { type: 'string', default: 'auto' },
      base: { type: 'string' },
      head: { type: 'string' },
      files: { type: 'string', multiple: true, default: [] },
      visual: { type: 'boolean', default: false },
      'dry-run': { type: 'boolean', default: false },
      'skip-fast': { type: 'boolean', default: false },
      'skip-backend': { type: 'boolean', default: false },
      'skip-frontend': { type: 'boolean', default: false },
      'skip-e2e': { type: 'boolean', default: false },
      'manage-stack': { type: 'boolean', default: false },
      'github-output': { type: 'string' },
    },
  });

  if (positionals.length > 1) {
    throw new Error(`Unexpected positional argument: ${positionals[1]}`);
  }

  return {
    command: positionals[0] ?? '',
    tier: values.tier,
    base: values.base,
    head: values.head,
    files: values.files,
    visual: values.visual,
    dryRun: values['dry-run'],
    skipFast: values['skip-fast'],
    skipBackend: values['skip-backend'],
    skipFrontend: values['skip-frontend'],
    skipE2e: values['skip-e2e'],
    manageStack: values['manage-stack'],
    githubOutput: values['github-output'],
  };
}

function executeStep(tool, commandArguments, { cwd, dryRun, env = process.env }) {
  const resolvedTool = resolveCommand(tool);
  const display = `${resolvedTool} ${commandArguments.join(' ')}`;

  if (dryRun) {
    console.log(`[dry-run] (cwd=${cwd}) ${display}`);
    return;
  }

  const isWindowsBatchTool = process.platform === 'win32' && (tool === 'npm' || tool === 'npx');
  const executable = isWindowsBatchTool ? 'cmd.exe' : resolvedTool;
  const executableArguments = isWindowsBatchTool
    ? ['/d', '/s', '/c', resolvedTool, ...commandArguments]
    : commandArguments;
  const childEnvironment = {
    NG_CLI_ANALYTICS: 'false',
    ...env,
  };

  const result = spawnSync(executable, executableArguments, {
    cwd,
    env: childEnvironment,
    stdio: 'inherit',
    shell: false,
  });

  if (result.error) {
    throw result.error;
  }

  if (result.status !== 0) {
    throw new Error(`Command failed (${result.status}): ${display}`);
  }
}

function runFast({ repositoryRoot, config, dryRun, skipBackend, skipFrontend }) {
  const webDirectory = resolve(repositoryRoot, 'src/web');
  const fastTimeouts = computeFastTimeouts(config);

  if (!skipBackend) {
    executeStep('dotnet', ['restore', 'Aspiready.slnx', '--locked-mode'], {
      cwd: repositoryRoot,
      dryRun,
    });
    executeStep('dotnet', ['format', 'Aspiready.slnx', '--verify-no-changes', '--no-restore'], {
      cwd: repositoryRoot,
      dryRun,
    });
    executeStep('dotnet', ['build', 'Aspiready.slnx', '-c', 'Release', '--no-restore'], {
      cwd: repositoryRoot,
      dryRun,
    });
    executeStep(
      'dotnet',
      [
        'test',
        '--project',
        'tests/Aspiready.Tests/Aspiready.Tests.csproj',
        '-c',
        'Release',
        '--no-build',
        '--filter-trait',
        'Category=Unit',
        '--timeout',
        `${fastTimeouts.backendUnitTestMinutes}m`,
      ],
      { cwd: repositoryRoot, dryRun },
    );
  }

  executeStep(process.execPath, ['--test', 'scripts/test-tiers.test.mjs'], {
    cwd: repositoryRoot,
    dryRun,
  });

  if (!skipFrontend) {
    executeStep('npm', ['run', 'brand:check'], { cwd: webDirectory, dryRun });
    executeStep('npx', ['prettier', '--check', '.'], {
      cwd: webDirectory,
      dryRun,
    });
    executeStep('npm', ['run', 'lint'], { cwd: webDirectory, dryRun });
    executeStep('npm', ['test'], { cwd: webDirectory, dryRun });
    executeStep('npm', ['run', 'build', '--', '--localize'], {
      cwd: webDirectory,
      dryRun,
    });
  }
}

function runPlanExecution(plan, { repositoryRoot, config, options }) {
  if (!options.skipFast) {
    runFast({
      repositoryRoot,
      config,
      dryRun: options.dryRun,
      skipBackend: options.skipBackend,
      skipFrontend: options.skipFrontend,
    });
  }

  if (plan.runBackend && !options.skipBackend) {
    for (const job of plan.backendJobs) {
      const dotnetArguments = [
        'test',
        '--project',
        'tests/Aspiready.Tests/Aspiready.Tests.csproj',
        '-c',
        'Release',
      ];

      if (!options.skipFast) {
        dotnetArguments.push('--no-build');
      }

      dotnetArguments.push('--filter', job.filter, '--timeout', `${job.testTimeoutMinutes}m`);
      executeStep('dotnet', dotnetArguments, {
        cwd: repositoryRoot,
        dryRun: options.dryRun,
      });
    }
  }

  if (!plan.runE2e || options.skipE2e) {
    return;
  }

  const webDirectory = resolve(repositoryRoot, 'src/web');

  if (options.manageStack) {
    executeStep('bash', ['.github/e2e/stack.sh', 'images'], {
      cwd: repositoryRoot,
      dryRun: options.dryRun,
    });
    executeStep('bash', ['.github/e2e/stack.sh', 'up'], {
      cwd: repositoryRoot,
      dryRun: options.dryRun,
    });
  }

  try {
    for (const job of plan.e2eJobs) {
      const playwrightArguments = ['playwright', 'test', ...job.specs];

      if (job.shard) {
        playwrightArguments.push('--shard', job.shard);
      }

      playwrightArguments.push('--global-timeout', String(job.globalTimeoutMs));
      const environment = job.visual ? { ...process.env, E2E_VISUAL: '1' } : process.env;
      executeStep('npx', playwrightArguments, {
        cwd: webDirectory,
        dryRun: options.dryRun,
        env: environment,
      });
    }
  } finally {
    if (options.manageStack) {
      executeStep('bash', ['.github/e2e/stack.sh', 'down'], {
        cwd: repositoryRoot,
        dryRun: options.dryRun,
      });
    }
  }
}

function resolveExecutionPlan({ tier, options, repositoryRoot, config, env }) {
  const resolvedTier = resolveTier(tier, env);
  const shouldResolveChangedFiles = resolvedTier !== 'full' || options.files.length > 0;
  const { changedFiles, forceFullLayer } = shouldResolveChangedFiles
    ? resolveChangedFiles({
        repositoryRoot,
        base: options.base,
        head: options.head,
        files: options.files,
        env,
      })
    : { changedFiles: [], forceFullLayer: false };

  return buildPlan({
    tier: resolvedTier,
    changedFiles,
    forceFullLayer,
    visual: options.visual,
    config,
    env,
  });
}

export function main(argv = process.argv.slice(2), repositoryRoot = defaultRepositoryRoot) {
  const options = parseArgs(argv);
  const config = loadConfig(resolve(repositoryRoot, 'scripts/test-tiers.config.json'));

  if (options.command === 'plan') {
    const plan = resolveExecutionPlan({
      tier: options.tier,
      options,
      repositoryRoot,
      config,
      env: process.env,
    });

    console.log(JSON.stringify(plan, null, 2));

    if (options.githubOutput) {
      mkdirSync(dirname(options.githubOutput), { recursive: true });
      appendFileSync(options.githubOutput, formatGitHubOutputs(plan), 'utf8');
    }

    return plan;
  }

  if (options.command === 'fast') {
    runFast({
      repositoryRoot,
      config,
      dryRun: options.dryRun,
      skipBackend: options.skipBackend,
      skipFrontend: options.skipFrontend,
    });

    return null;
  }

  if (options.command !== 'affected' && options.command !== 'full') {
    throw new Error(
      `Unknown command: ${options.command}. Expected one of: plan, fast, affected, full.`,
    );
  }

  const plan = resolveExecutionPlan({
    tier: options.command,
    options,
    repositoryRoot,
    config,
    env: process.env,
  });

  if (options.dryRun) {
    console.log(JSON.stringify(plan, null, 2));
  }

  runPlanExecution(plan, { repositoryRoot, config, options });

  return plan;
}

const isEntryPoint =
  process.argv[1] !== undefined && import.meta.url === pathToFileURL(resolve(process.argv[1])).href;

if (isEntryPoint) {
  try {
    main();
  } catch (error) {
    console.error(error instanceof Error ? error.message : String(error));
    process.exitCode = 1;
  }
}
