#!/bin/sh
# Checks the running local stack through Caddy. Exits non-zero on the first failure.
# Run from Git Bash after `docker compose ... up -d --wait`: bash deploy/local/smoke.sh
set -u
base="${1:-http://localhost:8080}"
fails=0

expect() { # expect <description> <expected> <actual>
	if [ "$2" = "$3" ]; then echo "ok   $1"; else echo "FAIL $1: expected $2, got $3"; fails=$((fails + 1)); fi
}
status() { curl -s -o /dev/null -w "%{http_code}" "$@"; }
header() { curl -sI "$1" | tr -d '\r' | grep -i "^$2:" | cut -d' ' -f2-; }

expect "PWA served" 200 "$(status "$base/")"
for s in identity inventory receipts notifications; do
	expect "$s ready" Healthy "$(curl -s "$base/api/$s/health/ready")"
done

# Internal endpoints must never be reachable from outside, at any depth or letter case.
for p in /internal/x /internal/a/b /api/identity/internal /api/identity/internal/x \
	/api/identity/internal/users/lookup /api/inventory/internal/inventories/1/members/2 /api/identity/INTERNAL/a/b; do
	expect "blocked $p" 404 "$(status -X POST "$base$p")"
	expect "blocked $p (empty body)" 0 "$(curl -s -X POST "$base$p" | wc -c | tr -d ' ')"
done

expect "SPA fallback" 200 "$(status "$base/fridges/123")"
expect "unknown API prefix" 404 "$(status "$base/api/nope/x")"
expect "index no-cache on /" no-cache "$(header "$base/" cache-control)"
expect "index no-cache on deep link" no-cache "$(header "$base/today" cache-control)"
expect "sw.js no-cache" no-cache "$(header "$base/sw.js" cache-control)"
expect "1 MB body limit" 413 "$(head -c 1100000 /dev/zero | status -X POST --data-binary @- "$base/api/identity/x")"

[ "$fails" -eq 0 ] && echo "all checks passed" || { echo "$fails check(s) failed"; exit 1; }
