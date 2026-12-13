# syntax=docker/dockerfile:1
# ---------- build ----------
FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npx ng build --configuration production

# ---------- runtime ----------
FROM nginx:1.29-alpine AS runtime
RUN apk add --no-cache openssl
# Templates are rendered with envsubst at start-up (HTTPS_PORT) into /etc/nginx/conf.d.
COPY docker/nginx.conf.template /etc/nginx/templates/default.conf.template
COPY docker/security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY --chmod=755 docker/40-self-signed-cert.sh /docker-entrypoint.d/40-self-signed-cert.sh
COPY --from=build /app/dist/Message-Frontend/browser /usr/share/nginx/html

ENV HTTPS_PORT=8443
EXPOSE 80 443
HEALTHCHECK --interval=15s --timeout=5s --retries=3 \
    CMD wget -q --spider --no-check-certificate https://127.0.0.1/ || exit 1
