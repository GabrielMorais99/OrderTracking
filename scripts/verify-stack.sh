#!/usr/bin/env bash
# =============================================================================
# verify-stack.sh — Diagnostico rapido da stack rodando via docker compose.
# =============================================================================
set -euo pipefail

color() { printf '\033[%sm%s\033[0m\n' "$1" "$2"; }
h1()    { color '1;36' "=== $* ==="; }

h1 "1) Status dos conteineres"
docker compose ps --format 'table {{.Service}}\t{{.State}}\t{{.Status}}'

h1 "2) /health da API"
curl -s -w '\nHTTP %{http_code}\n' http://localhost:5000/health

h1 "3) Jaeger: servicos detectados"
curl -s http://localhost:16686/api/services | jq -c '.data' 2>/dev/null || curl -s http://localhost:16686/api/services

h1 "4) MongoDB: contagem de documentos no cache"
docker compose exec -T mongo mongosh --quiet \
    --eval 'db.getSiblingDB("OrderTrackingCache").orderReadCache.countDocuments()'

h1 "5) RabbitMQ: fila 'orders'"
curl -s -u guest:guest 'http://localhost:15672/api/queues/%2F/orders' 2>/dev/null \
    | jq '{name, messages, messages_ready, consumers}' 2>/dev/null \
    || echo "(instale jq para formatar - ou veja em http://localhost:15672)"

h1 "6) Ultimos logs do Worker (persistencia/idempotencia)"
docker compose logs worker --tail 50 | grep -iE 'idempot|persistido|duplicate|Consumer' | tail -10 || true

h1 "OK — para ver traces visuais: http://localhost:16686"
