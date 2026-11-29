# Deploy

Full design: [docs/06-infrastructure.md](../docs/06-infrastructure.md).

## Local

From the repo root, in Git Bash:

```bash
bash deploy/local/setup.sh      # once: local .env and JWT keys (git-ignored)
docker compose -p mcarer-local --env-file deploy/local/.env \
  -f deploy/compose.yaml -f deploy/compose.local.yaml up -d --build --wait
```

- App: http://localhost:8080. API: `http://localhost:8080/api/<service>/...`. Postgres: `localhost:5432`.
- For the PWA with hot reload: `cd web && pnpm dev` (http://localhost:5173, proxies `/api` to `:8080`).
- Logs: `docker compose -p mcarer-local logs -f identity`, or files in `deploy/local/logs/`.
- Smoke check of the running stack (routing, blocked internal paths, cache headers, body limit): `bash deploy/local/smoke.sh`.
- Stop: `docker compose -p mcarer-local down`.

`postgres/init.sh` runs only on an empty volume. To re-run it locally (this **deletes the local database**):
`docker compose -p mcarer-local --env-file deploy/local/.env -f deploy/compose.yaml -f deploy/compose.local.yaml down -v`.

## Develop and Prod

Written in M4 (setup) and M8 (restore drill).
