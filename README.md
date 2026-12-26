# Imobi Manager

[![License: MIT](https://img.shields.io/badge/License-MIT-1d4ed8.svg)](LICENSE)

Sistema interno de gestão imobiliária para **locação**: cadastro de pessoas e imóveis, análise cadastral com bloqueio documental, contratos com PDF (Lei 8.245/91), mensalidades com baixa/estorno/recibo e repasse ao proprietário.

> **Escopo**: este é o **sistema interno** (Fase 1 do plano). O site público é um sistema distinto que consumirá a API pública versionada (Fases 2/3 — ver `docs/requisitos.md`).

## Como rodar (desenvolvimento)

Pré-requisitos: **.NET 10 SDK**, **Node 26+**, **Docker** (apenas PostgreSQL — o storage usa disco local por padrão).

> **Segredos nunca no repositório.** Toda credencial (banco, JWT, token público, MinIO e senhas do seed) vem de variáveis de ambiente, carregadas do `.env` (ignorado pelo Git). O `.env.example` lista todas as chaves.

```bash
# 0. Configuração de ambiente (obrigatório)
cp .env.example .env
# preencha os valores — gere com: openssl rand -hex 32

# 1. Banco (lê POSTGRES_* do .env)
docker compose up -d postgres          # PostgreSQL 19 em localhost:5432
# Upgrade note: existing dev checkouts whose pgdata volume was initialized under
# /var/lib/postgresql/data should inspect the active data dir and take a verified
# backup before recreating the postgres service (mount is now /var/lib/postgresql),
# and verify the restored cluster before starting the API.

# 2. API — cria o banco se necessário, aplica migrations e semeia a demonstração
./scripts/dev-api.sh                    # http://localhost:5080 — docs em /scalar/v1

# 3. Painel
cd apps/web && npm install && cd ../..
./scripts/dev-web.sh                    # http://localhost:5173 (proxy /api → 5080)

# 4. Site público (Fase 3 — sistema distinto)
cd apps/site && npm install && cd ../..
./scripts/dev-site.sh                   # http://localhost:5175
```

Os scripts carregam o `.env` da raiz e exportam as variáveis no formato do .NET
(`ConnectionStrings__Database`, `Jwt__Secret`, `ApiPublica__Token`, `ApiPublica__TokenFeeds`, `Seed__*`) e do
Next.js (`NEXT_PUBLIC_*`, `API_TOKEN`, `API_INTERNAL_URL` server-only).

### Credenciais do seed (apenas Development/Testing)

O seed de demonstração só roda em `Development` e `Testing`; em qualquer outro
ambiente a API apenas aplica migrations (e não cria o banco — `CREATE DATABASE`
também é só de dev, então o usuário da aplicação não precisa de privilégio
elevado).

As senhas iniciais **não ficam no código**: vêm de `Seed__AdminPassword`,
`Seed__CorretorPassword` e `Seed__FinanceiroPassword` no `.env` (mínimo 12
caracteres). Os e-mails padrão são `admin@imobiliaria.local`,
`corretora@imobiliaria.local` e `financeiro@imobiliaria.local`, e podem ser
sobrescritos por `Seed__AdminEmail`, `Seed__CorretorEmail` e
`Seed__FinanceiroEmail`.

O seed cria também pessoas (2 proprietários, 2 locatários — um sem documentos, para demonstrar o bloqueio — e 1 fiador), 3 imóveis, 8 cláusulas padrão e um contrato ativo com mensalidades (1 paga, 1 atrasada).

### Production with Docker (GHCR images)

The `imobi-manager-api`, `imobi-manager-web`, and `imobi-manager-site` images are published to **GHCR** by [docker-release.yml](.github/workflows/docker-release.yml) automatically whenever Release Please creates a release (or manually via `workflow_dispatch` / pushing an `imobi-manager-v*` or `v*` tag). Each release also attaches `docker-compose.prod.yml` and `.env.example`.

```bash
# 1. Download docker-compose.prod.yml and .env.example from the release (or clone the repo)
cp .env.example .env
# Fill in POSTGRES_*, Jwt__Secret (min 32 chars), ApiPublica__Token (min 16),
# ApiPublica__TokenFeeds (distinct from ApiPublica__Token, min 16),
# ApiPublica__BaseUrl (public API origin reachable by portal crawlers),
# Cors__Origens__0 (HTTPS origin), AllowedHosts (include ;api;127.0.0.1;localhost),
# and Bootstrap__AdminPassword (first boot only; remove it afterwards).

# 2. Internal system (PostgreSQL + API + Admin Panel at http://localhost:8080)
docker compose -f docker-compose.prod.yml up -d

# Optional: include the public site (:3000) and/or MinIO.
# Before enabling the site profile, set SITE_URL=https://site.example.com for the
# deployed public site origin (the copied default points to localhost).
docker compose -f docker-compose.prod.yml --profile site up -d
docker compose -f docker-compose.prod.yml --profile site --profile minio up -d

# Update version (adjust IMOBI_VERSION in .env; keep any enabled profiles in both
# pull and up, or set COMPOSE_PROFILES=site / COMPOSE_PROFILES=site,minio in .env)
docker compose -f docker-compose.prod.yml pull && docker compose -f docker-compose.prod.yml up -d
# Example with profiles:
docker compose -f docker-compose.prod.yml --profile site pull && docker compose -f docker-compose.prod.yml --profile site up -d
```

The `web` container runs **unprivileged Nginx** (port `8080`, bound to `127.0.0.1` by default via `WEB_BIND_ADDRESS` and pinned to `172.28.0.10` on the internal Docker network so the API's `ForwardedHeaders__KnownProxies__0` preserves real client IPs for per-IP rate limiting) and proxies `/api/` to `http://api:8080` — avoiding CORS. If you place an outer TLS-terminating reverse proxy in front of `web`, it **must** overwrite both `X-Forwarded-Proto` and `X-Forwarded-For` on every request (for nginx: `proxy_set_header X-Forwarded-Proto $scheme;` and `proxy_set_header X-Forwarded-For $remote_addr;` — never append to a client-supplied chain); set `ForwardedHeaders__ForwardLimit=2` and configure the outer proxy IP in `ForwardedHeaders__KnownProxies__1` so the API unwraps both hops to the real client IP. If the outer proxy forwards a client-supplied `X-Forwarded-For`, the API trusts the forged leftmost address and per-IP rate limiting and login lockout can be bypassed. Nginx preserves incoming `Host` (including port, falling back to `$host` when absent) and trusts `X-Forwarded-Proto` (`http`/`https`) only from loopback or the default Docker bridge gateway (`172.28.0.1`). If you change `INTERNAL_SUBNET` or place an ingress proxy on another IP, mount a matching `nginx.conf` so `geo $remote_addr $trust_forwarded_proto` trusts only that proxy. The `site` container (Next.js *standalone*) binds to `127.0.0.1` by default via `SITE_BIND_ADDRESS` (serve it through your TLS-terminating reverse proxy so lead submissions do not travel in cleartext) and reads `API_INTERNAL_URL`, `API_TOKEN`, `SITE_URL`, and `EMPRESA_*` at runtime on every request (changes apply on the first response, no rebuild needed) without exposing tokens to the browser; public API fetches keep their `revalidate` cache (60s, sitemap 3600s). When enabling `--profile site`, set `SITE_URL` in `.env` to the deployed site's public origin (e.g. `https://site.example.com`); the copied default (`http://localhost:5175`) would publish localhost URLs in `robots.txt` and `sitemap.xml`.

The optional `minio` profile uses [PGSTY Silo](https://github.com/pgsty/silo) (`docker.io/pgsty/silo`, release tag pinned by digest), a maintained drop-in fork of MinIO — same S3 API, `MINIO_*` env vars and `/data` volume — because community MinIO images are no longer published. Storage still uses the MinIO S3 client/config; set `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD` (8+ chars) for the container, matching `Storage__MinioAccessKey`/`Storage__MinioSecretKey`, `Storage__Provider=Minio`, and override `Storage__MinioEndpoint=minio:9000` (`.env.example` sets `localhost:9000` for host-based development, which would override the compose fallback).

> **Migrating an existing deployment from `LocalDisk` to `Minio`:** choosing `Minio` on a fresh installation needs no extra step. On an existing deployment with uploaded documents or photos, flipping `Storage__Provider` does **not** copy existing objects (they stay in the `apidata` volume while the API queries `Minio` using the same keys). Keep both stores intact, stop API writers, copy and verify all referenced objects into the target bucket, and only then reopen traffic. Rolling back after `Minio` accepts new writes requires reconciling those new objects back to `LocalDisk` first.

### Produção — fail-fast de segurança

Em `Production`, configure também `Cors__Origens__0` (origem HTTPS do navegador; use `Cors__Origens__1`, ... para mais origens) e `AllowedHosts` (host da API). Atrás de um reverse proxy, adicione o IP dele em `ForwardedHeaders__KnownProxies__0` para que o rate limiting use o IP real do cliente via `X-Forwarded-For`.

Production also requires `Cors__Origens__0` (an HTTPS web origin; add `Cors__Origens__1`, ... for more) and `AllowedHosts` (the API host name). Behind a reverse proxy, add its IP to `ForwardedHeaders__KnownProxies__0` so rate limiting partitions by the real client IP.

A API **não inicia** sem `Jwt__Secret` (mínimo 32 caracteres), `ApiPublica__Token`
(mínimo 16), `ApiPublica__TokenFeeds` (mínimo 16, diferente do token do site) e `ConnectionStrings__Database`. Em `Production`, esses valores
precisam vir explicitamente de variáveis de ambiente — não há fallback no código.
Storage: `Storage__Provider=Minio` + credentials (`Storage__MinioAccessKey`/`Storage__MinioSecretKey`);
em `Production` a API recusa subir sem credenciais. O `docker-compose.prod.yml` mantém o MinIO
apenas na rede interna do Compose, sem TLS (`Storage__MinioSecure=false`). Se você publicar o
MinIO, ponha TLS na frente e use `Storage__MinioSecure=true` (local dev MinIO também é HTTP, ver
`appsettings.Development.json`/`.env.example`).

**Admin inicial**: banco novo de produção não recebe dados de demonstração. O
primeiro Admin é criado no startup quando a tabela de usuários está vazia e
`Bootstrap__AdminPassword` (mínimo 8 caracteres) está definido — e-mail opcional
em `Bootstrap__AdminEmail` (padrão `admin@imobiliaria.local`). Remova
`Bootstrap__AdminPassword` do ambiente depois do primeiro boot. Sem ele, a API
loga um aviso de que não há usuários.

### Database upgrade — unique indexes

Migrations `PessoaCpfCnpjUnique` and `VistoriaContratoTipoUnique` create unique indexes on `pessoas("CpfCnpj")` (filtered by `IS NOT NULL`) and `vistorias("ContratoId", "Tipo")`. `VistoriaFotosTrigger` adds a trigger rejecting photo inserts for realized vistorias (the app still returns 409). If legacy rows contain duplicates, the migration aborts with a duplicate-group count (rollback) — fix/merge the duplicate rows and restart. Pre-check:

```sql
SELECT "CpfCnpj", count(*) FROM pessoas WHERE "CpfCnpj" IS NOT NULL GROUP BY 1 HAVING count(*) > 1;
SELECT "ContratoId", "Tipo", count(*) FROM vistorias GROUP BY 1, 2 HAVING count(*) > 1;
```

## Arquitetura (resumo — detalhes em `docs/requisitos.md`)

```
apps/
├── api/   .NET 10 — ASP.NET Core · EF Core 10 · Hangfire (jobs no PostgreSQL) · QuestPDF
│           Camadas: Domain (regras puras) · Data (EF) · Services (negócio) · Controllers (HTTP)
├── web/   React 19 + Vite + TypeScript + Material UI 9 · TanStack Query · axios · React Hook Form
└── site/  Next.js 16 — sistema distinto, via API pública
```

**Regras de negócio centrais** (todas com critério de aceitação em `docs/requisitos.md`):

- **Bloqueio documental (RF-CONT-02)**: contrato só é gerado com checklist aprovado de locatários e fiadores (RG *ou* CNH, CPF, comprovante de residência e renda, com validade). O 400 devolve as pendências nomeadas.
- **Prorata die (RF-CONT-06)**: a soma das mensalidades é exatamente o prazo × aluguel — 1ª e última parcelas proporcionais quando início/fim caem no meio do mês.
- **Multa rescisória (RF-CONT-07)**: aluguel × mínimo(meses vincendos, aluguéis pactuados), com cancelamento das pendentes futuras e imóvel devolvido a Disponível.
- **LGPD**: documentos sensíveis com auditoria de download (`documento_acessos`), RBAC por rota e senha/CPF nunca logados.

**Segurança**: JWT HS256 (issuer/audience/expiração validados) · BCrypt · rate limiting global 300/min + login 10/min (429) · CORS whitelist · uploads com whitelist de extensão/tamanho e nome sanitizado em Content-Disposition · bloqueio de path traversal · EF parametrizado · ProblemDetails (RFC 7807) consistente · Hangfire dashboard só para Admin.

## Documentação

- **`docs/requisitos.md`** — documento vivo: 57 requisitos RF/RNF com critérios de aceitação e status; toda mudança de comportamento atualiza o documento no mesmo commit.
- **API interativa** — `http://localhost:5080/scalar/v1` (OpenAPI em `/openapi/v1.json`).
- **Jobs** — dashboard `http://localhost:5080/hangfire` (login Admin): marcação diária de atrasadas às 06:00 e encerramento de contratos expirados às 06:15.
- **Issues** — trabalho pendente e dívida técnica em [github.com/brunoanhaia/imobi-manager/issues](https://github.com/brunoanhaia/imobi-manager/issues), com referência cruzada aos IDs de requisito (mapa em `docs/requisitos.md`).

## Roadmap

### Fases 1–3 + venda — concluídas ✅
Sistema interno completo (gestão, contratos, financeiro, documentos, venda), portais via feed VRSync, API pública v1 e site público Next.js — ver `docs/requisitos.md` para o rastreio completo.

### Suporte mobile — implementado ✅ (validação em device real pendente)
Site público mobile-first (RF-MOB-SITE-01..05) e painel focado em tarefas de campo (RF-MOB-PAINEL-01..06): navegação em drawer, listas em cartões, upload com câmera, wizard e checklist adaptados. Decisões D-MOB-01..04 registradas em `docs/requisitos.md` (PWA e app nativo adiados).

### Backlog de mercado — em andamento (sequência acordada B3→B6→B4→B2→B5→B7→B1→B8)

| # | Status |
|---|--------|
| **B3** Prestação de contas ao proprietário | ✅ PDF por competência/proprietário com repasse líquido e mora |
| **B6** Inadimplência ativa | ✅ multa 10% + juros 1%/mês pro rata die em toda atrasada e na prestação |
| **B4** Notificações | ✅ e-mail de vencimento (3 dias) e atraso via SMTP configurável, job 08:00 + disparo manual; WhatsApp aguarda provedor |
| **B7** Índices automáticos | ✅ IPCA acumulado 12m via IBGE com sugestão no reajuste; IGP-M manual (sem API pública) |
| **B5** Vistorias | ✅ laudo de entrada/saída com ambientes, fotos e PDF no detalhe do contrato |
| **B2** Boletos/PIX | ✅ arquitetura completa: emissão simulada e auditável (linha/PIX), acompanha baixa/estorno; produção aguarda credenciais do gateway |
| **B1** Informes/DIMOB | ✅ informe de rendimentos ao locador (PDF por ano-calendário); arquivo DIMOB fiscal aguarda validação do layout oficial com o contador |
| **B8** OCR de documentos | ✅ abstração + endpoint prontos; ativação aguarda escolha do provedor (nenhum dado é inferido sem OCR real) |

## Convenções do repositório

- **Conventional Commits** atômicos (`feat(api):`, `fix(web):`, `docs:`), histórico como auditoria.
- **Segredos só em ambiente**: `.env` (ignorado) + `.env.example` sem valores; `./scripts/check-secrets.sh` roda no CI e bloqueia `.env` versionado, chaves preenchidas em `appsettings` e valores já vazados.
- Monorepo simples: `apps/api` (.sln único) + `apps/web`; `site/` (Next.js) entrará na Fase 3.
- Pacotes pinados; migrations versionadas no repositório; seed idempotente.
