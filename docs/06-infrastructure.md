# 06 — Infrastructure

How the code is laid out, built, run and deployed. Decisions: [ADR-0001](adr/0001-monorepo.md) (monorepo), [ADR-0005](adr/0005-caddy-no-gateway.md) (Caddy), [ADR-0009](adr/0009-cloudflare-tunnel.md) (Cloudflare Tunnel).

`<domain>` below is a placeholder for the domain to be bought (Cloudflare Registrar, ~$10/year).

## Repository layout

One repo: `github.com/McArer/mcarer`.

```
mcarer/
  .github/workflows/
    ci.yml                    build + test on every PR and push
    deploy.yml                build images, deploy to the home server
  catalog/
    shared-catalog.json       the shared product catalog (see 02-domain-model.md)
  deploy/
    compose.yaml              the full stack for one environment
    compose.local.yaml        local overrides (build from source, ports, fakes)
    edge/compose.yaml         cloudflared, shared by Develop and Prod
    Caddyfile
    postgres/init.sh          creates schemas + one login per service
    env/example.env           every variable, documented, no values
  docs/
  src/
    shared/McArer.ServiceDefaults/
    Dockerfile                         one for all services (build arg SERVICE)
    Identity/McArer.Identity/
    Inventory/McArer.Inventory/
    Receipts/McArer.Receipts/
    Notifications/McArer.Notifications/
  tests/
    McArer.Identity.Tests/
    McArer.Inventory.Tests/
    McArer.Receipts.Tests/
    McArer.Notifications.Tests/
    McArer.ServiceDefaults.Tests/
    McArer.Receipts.Eval/      manual model comparison, not in CI
    McArer.TestSupport/        shared Testcontainers fixture, auth helpers, fakes
  web/                         the PWA (+ Dockerfile producing the Caddy image)
  McArer.slnx
  Directory.Build.props        nullable, warnings as errors, analyzers, LangVersion
  Directory.Packages.props     central NuGet versions
  global.json                  pins the .NET 10 SDK
  .editorconfig
```

### Inside a service

Feature folders (vertical slices), not layers. Lazy on purpose: one project per service.

```
McArer.Inventory/
  Program.cs
  Data/            InventoryDbContext, entity configurations, Migrations/
  Domain/          entities with their rules (Inventory, Membership, Item, Product…)
  Features/
    Fridges/       endpoints + request/response records + validators
    Members/
    Invites/
    Catalog/
    Items/
    Today/
    Internal/      /internal/* endpoints
  Clients/         IIdentityClient + HTTP implementation
  Seed/            CatalogSeedLoader
```

## Containers

| Container | Image | Notes |
|---|---|---|
| `postgres` | `postgres:17` | volume `pgdata`. `init.sh` runs on first start only |
| `identity`, `inventory`, `receipts`, `notifications` | `ghcr.io/mcarer/<service>:<tag>` | multi-stage Dockerfile: `dotnet/sdk:10.0` build → `dotnet/aspnet:10.0` runtime, non-root user. Port 8080 inside, not published |
| `web` | `ghcr.io/mcarer/web:<tag>` | built PWA + Caddyfile on `caddy:2` |
| `backup` | `prodrigestivill/postgres-backup-local` | nightly `pg_dump` at 03:00, keeps 14 daily |
| `cloudflared` (edge stack) | `cloudflare/cloudflared` | one tunnel for both environments |

Health checks on every service (`/health/ready`). `restart: unless-stopped` on every container. Services `depends_on` Postgres being healthy. Docker logging driver `json-file` with `max-size: 10m, max-file: 3`.

### Caddyfile

```caddyfile
{
    servers {
        trusted_proxies static private_ranges
        client_ip_headers CF-Connecting-IP
    }
}

:80 {
    @receipts path /api/receipts/*
    @other not path /api/receipts/*
    request_body @receipts {
        max_size 10MB
    }
    request_body @other {
        max_size 1MB
    }

    # `route` keeps this exact order. Without it Caddy would run handle_path before respond,
    # and internal endpoints would be reachable through the public prefix.
    route {
        # A regexp, not a glob: in Caddy `*` matches one path segment only, so `/api/*/internal/*`
        # would let `/api/identity/internal/users/lookup` through. Case-insensitive on purpose.
        @internal path_regexp (?i)^/(api/[^/]+/)?internal(/|$)
        respond @internal 404

        handle_path /api/identity/* {
            reverse_proxy identity:8080 {
                header_up X-Forwarded-For {client_ip}
            }
        }
        handle_path /api/inventory/* {
            reverse_proxy inventory:8080 {
                header_up X-Forwarded-For {client_ip}
            }
        }
        handle_path /api/receipts/* {
            reverse_proxy receipts:8080 {
                header_up X-Forwarded-For {client_ip}
            }
        }
        handle_path /api/notifications/* {
            reverse_proxy notifications:8080 {
                header_up X-Forwarded-For {client_ip}
            }
        }
        handle /api/* {
            respond 404
        }

        handle {
            root * /srv
            @immutable path /assets/*
            header @immutable Cache-Control "public, max-age=31536000, immutable"
            # Everything else (index.html for `/` and every app route, sw.js, manifest) must revalidate,
            # or an old index.html keeps pointing at deleted hashed assets after a deploy.
            @revalidate not path /assets/*
            header @revalidate Cache-Control "no-cache"
            try_files {path} /index.html
            file_server
        }
    }
}
```

Caddy listens on plain HTTP inside Docker. TLS ends at Cloudflare and the tunnel is encrypted.

## Environments

| | Local | Develop | Prod |
|---|---|---|---|
| Where | your PC | home server | home server |
| URL | `http://localhost:8080` (Vite dev on `:5173`) | `https://dev.<domain>` | `https://app.<domain>` |
| Compose project | `mcarer-local` | `mcarer-dev` | `mcarer-prod` |
| Deployed from | working copy | push to `develop` | push to `main` |
| Image tag | built locally | `develop` | `main` (+ `sha-<commit>` for rollback) |
| Database | own container | own container + volume | own container + volume |
| Receipt parser | `Fake` | `Claude` | `Claude` |
| Email | `Log` | `Resend` | `Resend` |
| OpenAPI docs | on | on | off |

Develop and Prod are fully separate: separate databases, keys, VAPID keys and internal API keys. Develop is publicly reachable but holds only test data. (Putting it behind Cloudflare Access is in the backlog.)

### Local development

- `docker compose -p mcarer-local -f deploy/compose.yaml -f deploy/compose.local.yaml up` runs Postgres, all services (built from source) and Caddy on `:8080`.
- Or run Postgres from compose and the services from the IDE. `compose.local.yaml` publishes Postgres on `5432`.
- `cd web && pnpm dev`. Vite proxies `/api` to `localhost:8080`.
- Web push works on `localhost` (browsers count it as a secure origin). Testing on a phone uses the Develop environment.

## Home server

The author's **Windows 11 PC with Docker Desktop** (WSL 2 backend), 16 GB RAM with about 6 GB free at all times. Two environments × (4 .NET services at ~100–150 MB + Postgres + Caddy) ≈ 1.5 GB, so there is plenty of headroom. The containers are Linux containers, so nothing in the services changes.

Files live under `C:\mcarer\{dev,prod,edge}\`, each with its `compose.yaml`, `.env`, `keys\`, `logs\`, `backups\`. Postgres data stays in a named Docker volume (fast). Logs and backups are bind-mounted to `C:\` on purpose, so they survive a Docker Desktop reset, which wipes volumes.

**Keeping it up.** A desktop PC isn't a server, so set these once:
- Windows power settings: sleep **never** when plugged in. Hibernate off.
- Docker Desktop → Settings → General: **Start Docker Desktop when you sign in**. Every service has `restart: unless-stopped`, so the stack comes back with Docker.
- Docker Desktop only starts after a user signs in. After a Windows Update reboot the app stays down until someone logs in. Either accept that (you'll notice) or turn on automatic sign-in for that account (`netplwiz`). Set Windows Update **active hours** so reboots happen at night.
- Optional `%UserProfile%\.wslconfig` with `memory=4GB` caps Docker's VM, so it can't squeeze the rest of the PC.

This is fine for one household and a few friends. The cost is that when the PC is off or rebooting, the app is down. Backups run at 03:00, so the PC must be on overnight.

## Cloudflare Tunnel

1. Buy `<domain>` in Cloudflare Registrar (DNS is then on Cloudflare automatically).
2. Zero Trust → Tunnels → create a tunnel, copy its token into `edge/.env`.
3. Public hostnames: `app.<domain>` → `http://mcarer-prod-web:80`, `dev.<domain>` → `http://mcarer-dev-web:80`.
4. The edge stack and both `web` containers share an external Docker network `mcarer-edge`.
5. Nothing is port-forwarded on the router. The tunnel connects outward.
6. Add the DNS records Resend asks for, so password-reset emails come from `no-reply@<domain>`.

## Secrets

Each environment's `C:\mcarer\<env>\.env` (never in git; `deploy/env/example.env` lists every variable):

| Variable | Used by | How to create |
|---|---|---|
| `POSTGRES_PASSWORD` | postgres superuser | `openssl rand -base64 24` |
| `IDENTITY_DB_PASSWORD`, `INVENTORY_DB_PASSWORD`, `RECEIPTS_DB_PASSWORD`, `NOTIFICATIONS_DB_PASSWORD` | each service + `init.sh` | same |
| `INTERNAL_API_KEY` | all services | `openssl rand -base64 32` |
| `ANTHROPIC_API_KEY` | receipts | Anthropic Console (separate key per environment, with a spend limit) |
| `RESEND_API_KEY` | identity | Resend dashboard |
| `EMAIL_FROM` | identity | `McArer <noreply@<domain>>`, on the domain verified in Resend |
| `VAPID_PUBLIC_KEY`, `VAPID_PRIVATE_KEY`, `VAPID_SUBJECT` | notifications | `npx web-push generate-vapid-keys`. Subject `mailto:<author email>` |
| `APP_BASE_URL` | identity (reset links), inventory (invite links) | `https://app.<domain>` |
| `IMAGE_TAG` | compose | `develop` / `main` |

JWT keys in `C:\mcarer\<env>\keys\` (run `openssl` from Git Bash, which ships with it):

```bash
openssl genrsa -out jwt-private.pem 2048
openssl rsa -in jwt-private.pem -pubout -out jwt-public.pem
```

`jwt-private.pem` is mounted only into `identity`. `jwt-public.pem` goes into all four.

## CI/CD (GitHub Actions)

**Branches:** `feature/*` → PR into `develop` → PR `develop` → `main` to release. Both `develop` and `main` are protected: PR required, CI must pass.

**`ci.yml`** (every PR and push):
- **dotnet:** setup .NET 10 → `dotnet build -warnaserror` → `dotnet test` (Testcontainers runs Postgres on the GitHub runner's Docker). The catalog seed validation test runs here.
- **web:** pnpm install → `lint` → `typecheck` → `vitest run` → `build`.

**`deploy.yml`** (push to `develop` or `main`):
1. **build** (GitHub-hosted): build the 5 images, push to GHCR as `ghcr.io/mcarer/<name>:<branch>` and `:sha-<commit>`.
2. **deploy** (`runs-on: [self-hosted, mcarer-home]`): PowerShell `Set-Location C:\mcarer\<env>; docker compose pull; docker compose up -d --wait; docker image prune -f`. `--wait` fails the job if a health check doesn't pass.

**Self-hosted runner safety:** the repo is public. The runner is only used by `deploy.yml`, which only triggers on `push` to protected branches, never on `pull_request`. Repo setting: require approval for workflows from outside contributors. The runner is the Windows build of the GitHub Actions runner, installed as a Windows service under the author's account (it must be in the `docker-users` group to reach Docker Desktop). Anyone who can run a job on it controls Docker, and through it the PC. That's why only pushes to protected branches may use it.

**Rollback:** set `IMAGE_TAG=sha-<previous>` in `.env` and `docker compose up -d`. Migrations are additive within a release (no destructive column drops in the same release that stops using them), so rolling back one version is safe.

## Backups

- Nightly dump per environment to `C:\mcarer\<env>\backups`, 14 days kept.
- Restore procedure (documented in `deploy/README.md` during M8 and tested once): stop services → `pg_restore` into a fresh volume → start.
- Copying backups off the machine is in the backlog. Until then, a disk failure loses data. That's accepted for v1.

## Logging

Each service writes JSON logs to the console (seen with `docker compose logs`) and to `C:\mcarer\<env>\logs\<service>-YYYYMMDD.log` (14 files kept). Levels: Information in Prod, Debug in Local. Never logged: passwords, tokens, receipt images/text, push keys.
