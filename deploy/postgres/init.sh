#!/bin/sh
# Runs once, on an empty data volume (postgres image entrypoint).
# One schema and one login per service; each login can only use its own schema.
set -eu

create_service() {
	schema="$1"
	role="$2"
	password="$3"
	psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" -v pw="$password" <<-SQL
		CREATE ROLE $role LOGIN PASSWORD :'pw';
		CREATE SCHEMA $schema AUTHORIZATION $role;
		ALTER ROLE $role SET search_path = $schema;
	SQL
}

create_service identity identity_svc "$IDENTITY_DB_PASSWORD"
create_service inventory inventory_svc "$INVENTORY_DB_PASSWORD"
create_service receipt receipts_svc "$RECEIPTS_DB_PASSWORD"
create_service notifications notifications_svc "$NOTIFICATIONS_DB_PASSWORD"

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<-SQL
	REVOKE ALL ON SCHEMA public FROM PUBLIC;
	-- Extensions need the superuser; Inventory's catalog search uses trigrams.
	CREATE EXTENSION IF NOT EXISTS pg_trgm SCHEMA inventory;
SQL
