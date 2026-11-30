# sk-api-dotnet-aspnet: the API family contract in C# (ASP.NET Core Minimal APIs on Kestrel). `make help` lists targets.
# The .NET SDK runs from its pinned image (scripts/tool.sh): Docker is the only requirement.
.DEFAULT_GOAL := help
.PHONY: help setup fmt lint test test-int run migrate migration config-check infra-ci quick up down docker-build smoke contract sim-up sim-smoke sim-down workflow-lint ci

DOTNET := scripts/tool.sh dotnet
SLN := SkApiDotnetAspnet.slnx
API := src/SkApiDotnetAspnet.Api
APP_ENV ?= local
export APP_ENV

help: ## List targets
	@grep -E '^[a-z-]+:.*## ' $(MAKEFILE_LIST) | awk -F':.*## ' '{printf "  %-14s %s\n", $$1, $$2}'

setup: ## Restore packages and the local tools (dotnet-ef)
	$(DOTNET) tool restore
	$(DOTNET) restore $(SLN)

fmt: ## dotnet format (whitespace, style, analyzers)
	$(DOTNET) format $(SLN)

lint: ## Formatting check, build with analyzers as errors, EF model in sync with the migrations
	$(DOTNET) format $(SLN) --verify-no-changes
	$(DOTNET) build $(SLN) --no-restore -warnaserror
	$(DOTNET) ef migrations has-pending-model-changes --project $(API) --no-build

test: ## Unit tests (TestServer in process, fake repository), line coverage >= 80 % (Microsoft.Testing.Platform)
	rm -f TestResults/coverage.cobertura.xml
	$(DOTNET) test --project tests/SkApiDotnetAspnet.Api.Tests --no-restore --timeout 120s --coverage \
	  --results-directory TestResults \
	  --coverage-output-format cobertura --coverage-output coverage.cobertura.xml \
	  --coverage-settings tests/SkApiDotnetAspnet.Api.Tests/coverage.runsettings
	scripts/coverage-gate.sh 80

test-int: ## One Testcontainers Postgres: migrations, the items query, ping (needs Docker)
	timeout 600 $(DOTNET) test --project tests/SkApiDotnetAspnet.Api.IntegrationTests --no-restore --timeout 300s

run: ## Run on the host network (needs `make up` for Postgres)
	PORT=13500 $(DOTNET) run --project $(API) -- serve

migrate: ## Apply the migrations for APP_ENV (default local)
	$(DOTNET) run --project $(API) -- migrate

migration: ## Add a migration: make migration NAME=AddSomething
	$(DOTNET) ef migrations add $(NAME) --project $(API) --output-dir Data/Migrations

# --- shared API family targets (templates/_fragments/apifam; contract in the phase 032 plan) -----------------
IMAGE ?= sk-api-dotnet-aspnet:local
VERSION ?= $(shell git rev-parse --short HEAD 2>/dev/null || echo dev)
AWS_TARGET ?= floci

config-check: ## The five env files: same keys, no secret values, deployed/prod rules (stdlib Python)
	python3 scripts/config_check.py

infra-ci: ## infra/ checks: fmt, validate, tflint, Trivy, terraform test with a mocked provider (no AWS)
	$(MAKE) -C infra ci

quick: setup lint test config-check infra-ci ## The cheap level: no compose stack, no Testcontainers

up: ## Local mode: Postgres + migrate + app on http://127.0.0.1:13500
	VERSION=$(VERSION) docker compose up -d --build --wait --wait-timeout 300

down: ## Stop the local stack and remove its volumes
	docker compose down -v --remove-orphans

docker-build: ## Build the image ($(IMAGE), labelled with the git SHA)
	docker build --build-arg VERSION=$(VERSION) -t $(IMAGE) .

smoke: ## The built image in compose (ephemeral ports) + the contract test
	scripts/smoke.sh $(IMAGE)

contract: ## The contract test against the running local stack (make up first)
	scripts/contract.sh http://127.0.0.1:13500

sim-up: docker-build ## localsim: Terraform on the emulator, then the ECS task definition run locally (slow)
	AWS_TARGET=$(AWS_TARGET) IMAGE=$(IMAGE) scripts/sim.sh up

sim-smoke: ## localsim: the contract test against http://127.0.0.1:13501
	scripts/sim.sh smoke

sim-down: ## localsim: stop the stack, destroy the emulator deploy, stop the emulator
	AWS_TARGET=$(AWS_TARGET) scripts/sim.sh down

workflow-lint: ## actionlint (with shellcheck) on the GitHub workflows, from its pinned image
	docker run --rm -v "$(CURDIR):/repo" -w /repo rhysd/actionlint:1.7.9 -no-color

ci: quick test-int docker-build smoke workflow-lint ## Everything the PR pipeline runs (the full level)

