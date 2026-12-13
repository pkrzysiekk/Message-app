#!/bin/sh
# Generates a self-signed certificate on first start unless one is mounted at
# /etc/nginx/certs/tls.crt + tls.key (e.g. a real certificate for your domain).
set -eu
CERT_DIR=/etc/nginx/certs
if [ -f "$CERT_DIR/tls.crt" ] && [ -f "$CERT_DIR/tls.key" ]; then
    echo "40-self-signed-cert: using the mounted certificate"
    exit 0
fi
mkdir -p "$CERT_DIR"
echo "40-self-signed-cert: generating a self-signed certificate for localhost"
openssl req -x509 -nodes -newkey rsa:2048 -days 825 \
    -keyout "$CERT_DIR/tls.key" -out "$CERT_DIR/tls.crt" \
    -subj "/CN=localhost" \
    -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" >/dev/null 2>&1
