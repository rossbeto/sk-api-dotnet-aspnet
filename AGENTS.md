# AGENTS.md: how to work on sk-api-dotnet-aspnet

This file is for AI coding agents (and people). It is the **only** project context you can rely on: read it
before changing anything, and keep it true when you change the project. `CLAUDE.md` points here.

sk-api-dotnet-aspnet is an API family starter in **C# (.NET 10 Minimal APIs on Kestrel)**, generated from the skeletons catalog
(`api-*` templates). Four other languages implement exactly the same contract, so keep to it: same endpoints,
same `make` targets, same environment model.

## Project map

| Path | What |
|---|---|
| `src/SkApiDotnetAspnet.Api/Program.cs` | the image's commands: serve, migrate, healthcheck |
| `src/SkApiDotnetAspnet.Api/App.cs` | wiring: Kestrel, logging, problem details, the repository |
| `src/SkApiDotnetAspnet.Api/Web/` | Endpoints, ProblemHandler, RequestLog |
| `src/SkApiDotnetAspnet.Api/Items/` | the domain, the repository port, the limit rule (no ASP.NET/EF) |
| `src/SkApiDotnetAspnet.Api/Data/` | AppDbContext, EfItemRepository, Migrations/ (EF Core) |
| `src/SkApiDotnetAspnet.Api/Settings.cs` | settings and the rules per environment |
| `tests/SkApiDotnetAspnet.Api.Tests/` | TestServer + fake repository, NetArchTest |
| `tests/SkApiDotnetAspnet.Api.IntegrationTests/` | one Testcontainers Postgres |
| `contract/openapi.yaml` | the API contract: change it first, then the code, then `tests/contract/api.hurl` |
| `config/<env>.env` | defaults per environment (`local`, `localsim`, `ci`, `stg`, `prod`); variables win |
| `compose.yaml` / `compose.sim.yaml` | local mode / localsim mode |
| `infra/` | Terraform for ECS Fargate (its own project: `make -C infra ci`; see `infra/README.md`) |
| `scripts/` | smoke, contract test, localsim, cloud migrations, the toolchain runner (`tool.sh`) |

## Prove every change: the ladder

Run the cheapest level that covers the change, then the next one up before you hand over.

| Level | Command | Proves | Needs |
|---|---|---|---|
| quick | `make quick` | lint, types, unit tests (coverage ≥ 80 %), the five env files, `infra/` plans | Docker (toolchain image) |
| full | `make ci` | + one real Postgres (`make test-int`), the image, the contract test against it (`make smoke`) | Docker |
| localsim | `make sim-up && make sim-smoke && make sim-down` | `infra/` applies on a local AWS emulator; the app runs with the task definition's environment | Docker, uv, the AWS CLI |

`make help` lists every target. Never claim a level you did not run.

## Recipes

**Add an endpoint**
1. Add the path to `contract/openapi.yaml` (request, responses, problem responses).
2. Add the route in `src/SkApiDotnetAspnet.Api/Web/Endpoints.cs`; errors go through the problem-details handler, never a raw message.
3. Database access goes through the repository port (`src/SkApiDotnetAspnet.Api/Items/Items.cs`) and its adapter
   (`src/SkApiDotnetAspnet.Api/Data/EfItemRepository.cs`); the HTTP layer never imports the adapter (the architecture test fails).
4. Test it in `tests/SkApiDotnetAspnet.Api.Tests/ApiTests.cs` with the fake repository; add a case to `tests/contract/api.hurl`.
5. `make quick`, then `make ci`.

**Add a table or a column**
1. Change the model in `Data/AppDbContext.cs`, then `make migration NAME=<What>` (dotnet-ef); `make lint` fails while the model and the migrations differ.
2. Read or write it in the adapter; extend the fake repository in the tests.
3. `make test-int` (real Postgres) and `make ci`. The app never migrates on start: `migrate` is a separate command.

**Add a configuration key**
1. Add it to all five `config/<env>.env` files (`make config-check` fails on a missing key).
2. Read and validate it in `src/SkApiDotnetAspnet.Api/Settings.cs` (rules per environment live there).
3. If ECS must set it, add it to the task definition's environment in `infra/modules/service/main.tf`.

**Add a secret**
1. Never write the value anywhere. In the env files, write a reference: `secretsmanager:sk-api-dotnet-aspnet/<env>/<name>`.
2. Create the secret in `infra/` and add it to the task definition's `secrets` (ECS injects it as a variable).
3. Deployed environments must refuse to start without it (a rule in `src/SkApiDotnetAspnet.Api/Settings.cs` + a test).

## Rules

- **Copy the existing pattern** before inventing one: the closest route, test, migration or setting.
- `serve` never migrates; secrets only through ECS; the HTTP layer never reaches the database adapter.
- **Never apply to real AWS** (`infra/` plans and the emulator only); the deploy pipeline does real deploys after
  a person sets it up.
- Keep the contract test green; if the contract changes, change `contract/openapi.yaml` and the hurl file first.
- Ports bind to 127.0.0.1; no stack traces in responses; JSON logs in deployed environments.
- **End every task with a report:** what changed, which levels of the ladder ran (with results), what was not
  verified and why, and what a person still has to do.

