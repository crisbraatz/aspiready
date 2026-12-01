# Deploy workflow: GHCR, SSH, environments

Sources:
- https://docs.github.com/en/actions/tutorials/publish-packages/publish-docker-images
- https://github.com/docker/login-action
- https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments
- https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-variables
- https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets
- https://docs.github.com/en/actions/reference/workflows-and-actions/reusing-workflow-configurations

## Publish images to GHCR

GitHub's tutorial uses job permissions `contents: read`, `packages: write`, `attestations: write`, `id-token: write`, and these steps (the tutorial pins by SHA):

```yaml
permissions:
  contents: read

jobs:
  publish:
    runs-on: ubuntu-latest
    timeout-minutes: 30
    permissions:
      contents: read
      packages: write
      attestations: write
      id-token: write
    steps:
      - uses: actions/checkout@<full-sha> # v7
        with:
          persist-credentials: false
      - uses: docker/login-action@<full-sha> # v4
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}
```

Per the login-action README the `GITHUB_TOKEN` is the documented credential for ghcr.io; it may be necessary to manage write and read access of Actions for the repository in the package's settings. The tutorial then uses `docker/metadata-action`, `docker/build-push-action` (`push: true`) and `actions/attest@v4` with the push digest and `push-to-registry: true`; pin each by SHA.

The project builds images with Aspire, not `docker/build-push-action`: `aspire publish` produces the compose output and `aspire do push` pushes container images. Those commands, their flags and how they authenticate to a registry are not covered by the pages read here: UNVERIFIED, take them from the aspire skill. Whatever builds the images, `docker/login-action` to `ghcr.io` must run first, and image names must be lowercase (`ghcr.io/${{ github.repository_owner }}/...`; lowercase requirement is general GHCR knowledge, UNVERIFIED here).

Tag images with the commit SHA (immutable) and deploy that tag; never deploy `latest`.

## Environments, variables, secrets

- Environments: required reviewers (up to 6, one approval suffices, prevent self-review optional), wait timer, deployment branch/tag restriction. Environment secrets and variables are available only to jobs that reference the environment and only after rules pass. Referencing a missing environment creates it with no rules, so create `staging` and `production` in settings first.
- Variables: repository, environment or organization level, read with `${{ vars.NAME }}`; usable in `if:`, job `name`, `runs-on`, `environment`. Unset gives empty string. Staging toggle: `if: ${{ vars.STAGING_ENABLED == 'true' }}`.
- Secrets: `gh secret set --env production NAME`; 48 KB limit; not available to Dependabot-triggered or fork PR workflows.

## SSH deploy (project design; no GitHub doc covers it: UNVERIFIED)

```yaml
  deploy-production:
    runs-on: ubuntu-latest
    timeout-minutes: 15
    environment: production
    concurrency:
      group: deploy-production
      cancel-in-progress: false
    steps:
      - name: Configure SSH
        env:
          SSH_PRIVATE_KEY: ${{ secrets.DEPLOY_SSH_KEY }}
          SSH_KNOWN_HOSTS: ${{ secrets.DEPLOY_KNOWN_HOSTS }}
        run: |
          install -m 700 -d ~/.ssh
          printf '%s\n' "$SSH_PRIVATE_KEY" > ~/.ssh/id_deploy
          chmod 600 ~/.ssh/id_deploy
          printf '%s\n' "$SSH_KNOWN_HOSTS" > ~/.ssh/known_hosts
      - name: Deploy
        env:
          DEPLOY_HOST: ${{ secrets.DEPLOY_HOST }}
          DEPLOY_USER: ${{ secrets.DEPLOY_USER }}
          IMAGE_TAG: ${{ github.sha }}
        run: |
          ssh -i ~/.ssh/id_deploy -o StrictHostKeyChecking=yes "$DEPLOY_USER@$DEPLOY_HOST" \
            "IMAGE_TAG=$IMAGE_TAG docker compose pull && IMAGE_TAG=$IMAGE_TAG docker compose up -d"
```

Rules: pin the server host key in a secret (`StrictHostKeyChecking=yes`, never `no`); a dedicated deploy key limited on the server (forced command or restricted user); never `set -x` or `echo` secret values; the host and user are secrets too if treated as sensitive; the VPS logs into ghcr.io with its own read-only token (`read:packages`), not the workflow token (the workflow token expires at job end). Private-key secret is multi-line: the docs page read does not cover multi-line handling (UNVERIFIED), so verify the key round-trips in a throwaway repository.

Health check after deploy: curl the public `/health` endpoint with retries and fail the job (and the environment deployment) if it does not turn healthy; keep the previous tag value as an output or file on the server for rollback.

## Staging toggle and production approval

```yaml
  deploy-staging:
    if: ${{ vars.STAGING_ENABLED == 'true' }}
    environment: staging
  deploy-production:
    needs: [deploy-staging]
    if: ${{ !cancelled() && (needs.deploy-staging.result == 'success' || needs.deploy-staging.result == 'skipped') }}
    environment: production
```

If a dependency is skipped, the dependent is skipped unless an `if:` such as the one above lets it continue (documented behavior for `needs` with `always()`); the `needs.*.result` value `skipped` is UNVERIFIED on the pages read. Reviewer requirements live in the environment settings only.

## Reusable workflow for the deploy steps

`deploy.yml` with `on: workflow_call: inputs: {environment: string, image-tag: string}: secrets: {...}`, called twice. Secrets must be passed explicitly (or `secrets: inherit`); the called workflow receives `GITHUB_TOKEN` automatically; `environment:` inside the called job still applies protection rules.
