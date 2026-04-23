#!/usr/bin/env bash
# =============================================================================
# smoke-test.sh — Valida ponta-a-ponta a stack rodando via docker compose.
# -----------------------------------------------------------------------------
# Cenarios exercitados:
#   1) Health check da API.
#   2) POST /orders com Id novo → espera 202 Accepted (apenas enfileira).
#   3) Aguarda o Worker consumir a fila e persistir no SQL.
#   4) GET /orders (lista paginada) → espera ver o novo pedido.
#   5) GET /orders/{id} → leitura via cache Mongo (read-through).
#   6) POST com o MESMO Id → o Worker reconhece e descarta como duplicata
#      (idempotencia). A API aceita o 202 novamente porque o desenho deixa
#      a idempotencia para o consumer — o log do worker mostra "Duplicate".
#
# Uso:
#   bash scripts/smoke-test.sh
#   (ou ./scripts/smoke-test.sh apos chmod +x)
# =============================================================================
set -euo pipefail

BASE_URL="${BASE_URL:-http://localhost:5000}"
OID="${OID:-$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)}"
CID="smoke-$(date +%s)"
PAYLOAD=$(cat <<JSON
{"id":"$OID","cliente":"Cliente Smoke Test","valor":199.90,"dataPedido":"2026-04-23T02:00:00Z"}
JSON
)

color() { printf '\033[%sm%s\033[0m\n' "$1" "$2"; }
h1()    { color '1;36' "\n=== $* ==="; }

h1 "1) GET $BASE_URL/health"
curl -s -w 'HTTP %{http_code}\n' "$BASE_URL/health"

h1 "2) POST $BASE_URL/orders (Id=$OID, CorrelationId=$CID)"
curl -s -w '\nHTTP %{http_code}\n' \
  -H 'Content-Type: application/json' \
  -H "X-Correlation-Id: $CID" \
  --data-binary "$PAYLOAD" \
  "$BASE_URL/orders"

h1 "3) Aguardando o Worker consumir a fila (4s)..."
sleep 4

h1 "4) GET $BASE_URL/orders?page=1&pageSize=5"
curl -s "$BASE_URL/orders?page=1&pageSize=5"
echo

h1 "5) GET $BASE_URL/orders/$OID (cache Mongo + SQL)"
curl -s -w '\nHTTP %{http_code}\n' "$BASE_URL/orders/$OID"

h1 "6) POST duplicado com o mesmo Id (idempotencia)"
curl -s -w '\nHTTP %{http_code}\n' \
  -H 'Content-Type: application/json' \
  -H "X-Correlation-Id: $CID-dup" \
  --data-binary "$PAYLOAD" \
  "$BASE_URL/orders"

h1 "OK — procure 'Idempotência' nos logs do worker:"
echo "  docker compose logs worker --tail 30 | grep -i idempot"
