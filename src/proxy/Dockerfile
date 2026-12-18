FROM docker.io/library/node:26.15.1-alpine@sha256:5f34ae846dc28d3666d2929d94301a3cf79ca946c36f467525ee869dfb171e33 AS build
WORKDIR /repo/src/web
COPY src/web/package.json src/web/package-lock.json ./
RUN npm ci
COPY product.json /repo/product.json
COPY brand/ /repo/brand/
COPY src/web/ ./
RUN npm run build -- --localize

FROM docker.io/library/caddy:2.11.9@sha256:4851e54a46b206517c574821bb5cc67f170d2156041e9fbc4c9193b45e84a75b
COPY src/proxy/Caddyfile /etc/caddy/Caddyfile
COPY --from=build /repo/src/web/dist/web/browser/ /srv/

RUN setcap cap_net_bind_service=+ep /usr/bin/caddy \
    && addgroup -S -g 10001 caddy \
    && adduser -S -D -H -u 10001 -G caddy caddy \
    && chown -R caddy:caddy /data /config

ENV ENVIRONMENT=production

USER caddy
