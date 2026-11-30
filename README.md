# sk-api-dotnet-aspnet

sk-api-dotnet-aspnet: generated from the skeletons catalog

Generated from the `api-dotnet-aspnet` template of the skeletons catalog: the **API family** starter in C#.
.NET 10 LTS, ASP.NET Core **Minimal APIs on Kestrel** (the built-in server: no IIS, no nginx in the container),
EF Core with Npgsql, built-in problem details, JSON console logs with request ids, a chiseled non-root image, and
Terraform for ECS Fargate in `infra/`. **Docker is the only requirement**: the SDK runs from its pinned image
(`scripts/tool.sh`; `TOOLCHAIN=local` uses your own .NET 10 SDK).

> Generated in the catalog's generation pass (2026-11-30) and **not yet verified** by the catalog harness.

## Quick start

```bash
make setup      # dotnet tool restore + restore
make quick      # format check + build (analyzers as errors) + unit tests + config-check + infra checks
make up         # local mode: http://127.0.0.1:13500/api/v1/items
make contract   # the family's contract test against it
make down
```

## Endpoints (the API family contract)

| Path | Database | Returns |
|---|---|---|
| `GET /api/v1/ping` | no | `{"message": "pong", "service", "version", "env"}` |
| `GET /api/v1/items?limit=N` | yes | `{"items": [{"id", "name", "created_at"}], "count"}`; `limit` 1–100 (default 20), otherwise `422` |
| `GET /healthz` | no | `{"status": "ok"}`: liveness (Docker `HEALTHCHECK`, load balancer) |
| `GET /readyz` | yes (2 s) | `{"status": "ready"}` or `503` |

Errors are RFC 9457 problem details (`application/problem+json`). The contract is `contract/openapi.yaml`;
`tests/contract/api.hurl` checks a running stack against it (`make smoke`, `make contract`, `make sim-smoke`).
The same contract, Makefile targets and tests exist in the catalog's other `api-*` templates (Python, Go, Java,
.NET, Rust), so the languages can be compared one to one.

## Three modes

| Mode | `APP_ENV` | Start | What runs |
|---|---|---|---|
| **local** | `local` | `make up` (stop: `make down`) | compose: `postgres:18` + `migrate` (one shot) + the app on http://127.0.0.1:13500 |
| **localsim** | `localsim` | `make sim-up`, `make sim-smoke`, `make sim-down` | Terraform (`infra/`) applied to a local AWS emulator (Floci, or `AWS_TARGET=aws-emulator`), then the ECS task definition run locally on http://127.0.0.1:13501 |
| **cloud** | `ci` / `stg` / `prod` | `make -C infra ci`; real deploys by the pipeline | ECS Fargate behind an ALB, RDS Postgres, ECR (`infra/`) |

**One image, three commands:** `serve` (default), `migrate` (apply the migrations with EF Core migrations, then
exit) and `healthcheck`. The app never migrates on start: compose runs `migrate` first, and the deploy pipeline
runs it as a one-off ECS task (`scripts/run-migrations.sh`) before the service update.

**Configuration:** environment variables, with the defaults per environment in `config/<APP_ENV>.env` (inside the
image). The task definition sets `APP_ENV`, `LOG_FORMAT` and the database location; ECS injects `DB_PASSWORD` from
Secrets Manager. A value starting with `secretsmanager:` is a reference, treated as "not set": a deployed
environment refuses to start without the real value. `make config-check` checks the five files.

### localsim: what it proves and what it does not

| Proven | Not proven (emulator limits) |
|---|---|
| `infra/` applies (ECR, ECS cluster/service/task definition, RDS, secret, ALB, IAM) | Fargate tasks: emulators run none, so the service has zero tasks there |
| The app starts with the task definition's exact environment and its secret (variable names, port, command) | Load balancer traffic, IAM policy evaluation, security groups |
| `migrate` + `serve` with the deployed configuration (JSON logs, `APP_ENV` rules) | RDS itself: the database is a compose Postgres (password from the emulated secret) |

If the emulator's ECR refuses pushes, the local image tag is used (the script says so). If the emulated RDS
leaves its managed secret empty, the script stores a generated password in the emulator's Secrets Manager.

## Commands

| Target | Does | Level |
|---|---|---|
| `make setup` | toolchain and dependencies | quick |
| `make lint` | formatter check + linters | quick |
| `make test` | unit tests (in process, fake repository), coverage ≥ 80 % | quick |
| `make config-check` | the five env files | quick |
| `make infra-ci` | `infra/`: fmt, validate, tflint, Trivy, `terraform test` (mocked provider) | quick |
| `make quick` | all of the above: no compose stack, no Testcontainers | quick |
| `make test-int` | one Testcontainers Postgres: migrations, the items query, readiness | full |
| `make docker-build` / `make smoke` | build the image / run it in compose + the contract test | full |
| `make ci` | `quick` + `test-int` + `docker-build` + `smoke` + `workflow-lint` | full |
| `make up` / `make down` / `make contract` | local mode | |
| `make sim-up` / `make sim-smoke` / `make sim-down` | localsim mode (slow; never in `make ci`) | slow |

## Cloud (AWS)

`infra/` is the catalog's `iac-terraform` template rendered for this service (container port 8000, health check
`/healthz`, RDS Postgres with a managed secret); see `infra/README.md`. Nothing here deploys to real AWS by itself:
`.github/workflows/deploy.yml` builds the image once and promotes it ci → stg → prod after the one-time setup
(the catalog's USER-ACTIONS U-09), running `migrate` as a one-off task before each service update.


## Layout

```
src/SkApiDotnetAspnet.Api/
  Program.cs          the image's commands: serve | migrate | healthcheck
  App.cs              wiring: settings -> logging -> repository -> Kestrel + Minimal APIs (+ the commands)
  Settings.cs         variables win over config/<APP_ENV>.env; rules per environment
  Items/              the domain: Item, IItemRepository, the limit rule (no ASP.NET/EF: ArchitectureTests)
  Data/               AppDbContext, EfItemRepository (no tracking), Migrations/ (EF Core)
  Web/                Endpoints (MapGroup), ProblemHandler (IExceptionHandler), RequestLog (request id + access log)
tests/SkApiDotnetAspnet.Api.Tests/              TestServer + fake repository, settings, limits, NetArchTest
tests/SkApiDotnetAspnet.Api.IntegrationTests/   one Testcontainers Postgres: migrations, query, ping
```

.NET 10 is the LTS release (supported to November 2028); .NET 11 (STS) is out, the starter stays on LTS.

| Choice here | Alternative |
|---|---|
| Minimal APIs | MVC controllers (attribute routing, filters; more ceremony) |
| EF Core (no tracking for reads) | Dapper (plain SQL, smaller) |
| JSON console logger | Serilog (sinks, enrichers) |

Add a migration: `make migration NAME=AddSomething` (dotnet-ef from the local tool manifest), then `make migrate`
(local) or `make test-int`. `make lint` fails when the model and the migrations differ.
