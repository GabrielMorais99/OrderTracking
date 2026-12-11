# OrderTracking — integração de pedidos (API + fila + SQL + React)

[![CI](https://github.com/GabrielMorais99/OrderTracking/actions/workflows/ci.yml/badge.svg)](https://github.com/GabrielMorais99/OrderTracking/actions/workflows/ci.yml) [![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

Recebimento de pedidos com escrita assíncrona: a API **não** persiste pedidos no `POST` (apenas publica na fila); o **worker** consome, valida, aplica idempotência por `Id` e grava no **SQL Server**. Leituras (`GET`) vêm do banco; **MongoDB** é usado como cache de leitura. Observabilidade com **Serilog** estruturado e **OpenTelemetry** exportando para **Jaeger**.

## Visão da solução

1. Cliente chama `POST /orders` → validação (FluentValidation) → publicação JSON no RabbitMQ → **202 Accepted**.
2. Worker consome a fila → valida de novo → se `Id` já existir, trata como duplicata (ack) → senão `INSERT` no SQL + invalidação do cache.
3. `GET /orders` e `GET /orders/{id}` consultam o SQL; com Mongo configurado (padrão no Compose), `GET` por id pode usar cache _read-through_.

## Arquitetura (Clean Architecture leve)

| Camada         | Projetos                                                                                                        |
| -------------- | --------------------------------------------------------------------------------------------------------------- |
| Domínio        | `OrderTracking.Domain` — entidade `Order`, enum de status                                                       |
| Aplicação      | `OrderTracking.Application` — DTOs, validadores, serviços, portas (`IOrderQueuePublisher`, repositórios, cache) |
| Infraestrutura | `OrderTracking.Infrastructure` — EF Core, RabbitMQ 7.x, MongoDB, health checks                                  |
| Entrada        | `OrderTracking.Api`, `OrderTracking.Worker`                                                                     |

## Tecnologias

- **.NET 10** (`net10.0` em todos os projetos).
- ASP.NET Core Web API, EF Core 10, SQL Server 2022, RabbitMQ.Client 7, Serilog 10, FluentValidation 12, Swagger (Swashbuckle 10), xUnit, Moq, OpenTelemetry (OTLP → Jaeger).
- MongoDB 7 (cache de leitura).
- Frontend: React + TypeScript + Vite 7, Axios.
- Docker Compose: API, Worker, SQL Server, RabbitMQ, MongoDB, Jaeger, Nginx com build estático do React.

## Pré-requisitos

- Docker Desktop **ou** Docker Engine em WSL2 (para rodar o Compose completo).
- (Opcional, para rodar sem Docker) [.NET SDK 10](https://dotnet.microsoft.com/download) e Node.js 20+.

## Como rodar com Docker Compose

Na raiz do repositório:

```bash
docker compose up --build
```

| Serviço                                | URL / endereço                                          |
| -------------------------------------- | ------------------------------------------------------- |
| Frontend (Nginx servindo o build Vite) | <http://localhost:3000>                                 |
| API (Swagger)                          | <http://localhost:5000/swagger>                         |
| RabbitMQ Management                    | <http://localhost:15672> (`guest` / `guest`)            |
| MongoDB                                | `mongodb://localhost:27017` (base `OrderTrackingCache`) |
| Jaeger UI (traces OTel)                | <http://localhost:16686>                                |
| SQL Server                             | `localhost,1433` (`sa` / `Your_password123!`)           |

Após um `POST`, aguarde o worker processar para o pedido aparecer no `GET`.

## Como rodar localmente (sem Docker)

1. Suba SQL Server e RabbitMQ (ou use instâncias locais) e ajuste `ConnectionStrings:Default` e `Rabbit` em `src/OrderTracking.Api/appsettings.Development.json`.
2. Aplicar migrations (ou deixar a API migrar ao subir):
    ```bash
    dotnet ef database update -p src/OrderTracking.Infrastructure -s src/OrderTracking.Api
    ```
3. API:
    ```bash
    dotnet run --project src/OrderTracking.Api
    ```
4. Worker (outro terminal):
    ```bash
    dotnet run --project src/OrderTracking.Worker
    ```
5. Frontend:
    ```bash
    cd src/OrderTracking.Web
    npm install
    npm run dev
    ```
    O Vite usa porta **3000** e `VITE_API_URL=http://localhost:5000` (`.env.development`).

## Endpoints

| Método | Rota                         | Descrição                                                                                                                                               |
| ------ | ---------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- |
| POST   | `/orders`                    | Corpo: `id`, `cliente`, `valor`, `dataPedido`. Resposta **202 Accepted** com `orderId`, `correlationId`, `message`. Header opcional `X-Correlation-Id`. |
| GET    | `/orders/{id}`               | Detalhe do pedido persistido.                                                                                                                           |
| GET    | `/orders?page=1&pageSize=20` | Lista paginada.                                                                                                                                         |
| GET    | `/health`                    | Health checks (SQL + Rabbit fora do modo de teste).                                                                                                     |

## Observabilidade

- **Serilog**: console + arquivo rotativo (`logs/api-*.log`, `logs/worker-*.log`).
- **Correlation id**: header `X-Correlation-Id` (gerado se ausente), propagado em logs.
- **OpenTelemetry**: tracing (ASP.NET + HttpClient) e métricas (runtime) exportadas via OTLP/gRPC. No Compose, o destino é o **Jaeger** (`http://jaeger:4317`); abra <http://localhost:16686> e selecione `OrderTracking.Api` ou `OrderTracking.Worker` para ver os spans do request → fila → consumidor.
- Desligar OTel: setar `OpenTelemetry__Enabled=false` no ambiente.

## MongoDB (cache de leitura)

Quando `Mongo:ConnectionString` e `Mongo:Database` estão preenchidos (o Compose já preenche), o `MongoOrderReadCache` armazena cópias para leitura rápida em `GET /orders/{id}`; o SQL continua sendo a fonte da verdade. Sem configuração, o `NoOpOrderReadCache` é injetado (fallback seguro).

## Pipelines de CI/CD

Dois pipelines equivalentes estão prontos na raiz:

- **Azure DevOps** — `azure-pipelines.yml` com stages `Build` (restore/build/test + cobertura) e `Docker` (build das 3 imagens). Há um bloco comentado para `Docker@2 push` em um ACR.
- **GitHub Actions** — `.github/workflows/ci.yml` espelho (jobs `build-test` e `docker-build`).

Ambos usam o SDK **10.0.x** e rodam em `ubuntu-latest`.

## Testes

```bash
dotnet test
```

- **Unitários** (`tests/OrderTracking.UnitTests`): validador de `CreateOrderRequest`, idempotência no `OrderPersistenceService` (mock).
- **Integração** (`tests/OrderTracking.IntegrationTests`): `WebApplicationFactory` com `Test:InMemory=true`, fila fake e chamadas HTTP reais a `POST/GET`.

## Scripts de demo

Na pasta `scripts/` existem dois utilitários para apresentar/validar a stack:

```bash
bash scripts/smoke-test.sh     # Executa POST -> GET -> GET/{id} -> POST duplicado
bash scripts/verify-stack.sh   # Mostra status, health, Jaeger, Mongo e logs do worker
```

Ambos assumem que a stack foi levantada com `docker compose up --build`.

## Estrutura de pastas

```
OrderTracking.sln
src/
  OrderTracking.Api/
  OrderTracking.Application/
  OrderTracking.Domain/
  OrderTracking.Infrastructure/
  OrderTracking.Worker/
  OrderTracking.Web/              # React + Vite
tests/
  OrderTracking.UnitTests/
  OrderTracking.IntegrationTests/
docker/
  api.Dockerfile
  worker.Dockerfile
  web.Dockerfile
  nginx.default.conf
docker-compose.yml
azure-pipelines.yml
.github/workflows/ci.yml
README.md
```

## Decisão: `Id` como `Guid`

Alinhado a integrações JSON/HTTP, natural como chave de idempotência e índice único no banco.

---

Licença: uso de portfólio / teste técnico. Ajuste senhas e endpoints antes de qualquer ambiente real.
