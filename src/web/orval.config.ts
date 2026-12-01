import { defineConfig } from 'orval';

export default defineConfig({
  api: {
    input: { target: '../Aspiready.Api/openapi/Aspiready.Api.json' },
    output: {
      client: 'angular',
      mode: 'tags-split',
      target: 'src/app/api/generated',
      schemas: 'src/app/api/generated/model',
      clean: true,
      override: { header: false, angular: { retrievalClient: 'httpClient' } },
    },
    hooks: { afterAllFilesWrite: 'prettier --write' },
  },
});
