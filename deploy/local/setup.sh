#!/bin/sh
# Creates deploy/local/.env and deploy/local/keys/ for local runs. Never overwrites existing files.
# Run from Git Bash: bash deploy/local/setup.sh
set -eu
cd "$(dirname "$0")"

secret() { openssl rand -base64 "$1" | tr -d '\n/+='; }

if [ ! -f .env ]; then
	cat > .env <<EOF
IMAGE_TAG=local
ASPNETCORE_ENVIRONMENT=Development
OPENAPI_ENABLED=true
POSTGRES_PASSWORD=$(secret 24)
IDENTITY_DB_PASSWORD=$(secret 24)
INVENTORY_DB_PASSWORD=$(secret 24)
RECEIPTS_DB_PASSWORD=$(secret 24)
NOTIFICATIONS_DB_PASSWORD=$(secret 24)
INTERNAL_API_KEY=$(secret 48)
APP_BASE_URL=http://localhost:8080
EMAIL_FROM=McArer <noreply@localhost>
EOF
	echo "created deploy/local/.env"
fi

mkdir -p keys logs
if [ ! -f keys/jwt-private.pem ]; then
	openssl genrsa -out keys/jwt-private.pem 2048 2>/dev/null
	openssl rsa -in keys/jwt-private.pem -pubout -out keys/jwt-public.pem 2>/dev/null
	echo "created deploy/local/keys/"
fi
