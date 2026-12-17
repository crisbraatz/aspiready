FROM docker.io/restic/restic:0.20.0@sha256:93999df80d4ac6cb148e82d2ef1fe6a81996f17ff535e772723538211b31555a AS restic
FROM docker.io/rclone/rclone:1.76.1@sha256:62dae32d3bf7a5d665b6bdb184ae8a154f94a4ef3481de0172d9f25768166134 AS rclone

FROM docker.io/library/postgres:19.0-alpine@sha256:c11abae8b93955fd349fc6aa13cb13b950b8dd7a9317ed11d48f87446a2e641b
ARG TARGETARCH

RUN apk add --no-cache bash curl ca-certificates \
    && case "${TARGETARCH}" in \
        amd64) SUPERCRONIC_SHA256="e618162b8c48b42027460defcfebf68349011c99c65e263a9965623a035be48f" ;; \
        arm64) SUPERCRONIC_SHA256="24b5a952bd025cb4d49f900b9c68e3d7c525e155296b08457cb9bc6514be2a1d" ;; \
        *) echo "Unsupported TARGETARCH: ${TARGETARCH}" >&2; exit 1 ;; \
    esac \
    && curl -fsSL "https://github.com/aptible/supercronic/releases/download/v0.2.52/supercronic-linux-${TARGETARCH}" -o /usr/local/bin/supercronic \
    && printf '%s  %s\n' "${SUPERCRONIC_SHA256}" "/usr/local/bin/supercronic" | sha256sum -c - \
    && chmod 0755 /usr/local/bin/supercronic

COPY --from=restic /usr/bin/restic /usr/local/bin/restic
COPY --from=rclone /usr/local/bin/rclone /usr/local/bin/rclone
COPY backup/scripts/aspiready-backup /usr/local/bin/aspiready-backup

RUN chmod 0755 /usr/local/bin/aspiready-backup \
    && addgroup -S -g 10001 backup \
    && adduser -S -D -H -u 10001 -G backup backup \
    && mkdir -p /var/lib/backup /tmp/backup \
    && chown -R backup:backup /var/lib/backup /tmp/backup \
    && chmod 0700 /var/lib/backup /tmp/backup

USER backup
ENTRYPOINT ["/usr/local/bin/aspiready-backup"]
CMD ["daemon"]
