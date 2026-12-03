# Imobi Manager

Sistema interno de gestão imobiliária para **locação**: cadastro de pessoas e imóveis, análise cadastral com bloqueio documental, contratos com PDF (Lei 8.245/91), mensalidades com baixa/estorno/recibo e repasse ao proprietário.

> **Escopo**: este é o **sistema interno** (Fase 1 do plano). O site público é um sistema distinto que consumirá a API pública versionada (Fases 2/3 — ver `docs/requisitos.md`).

## Como rodar (desenvolvimento)

Pré-requisitos: **.NET 10 SDK**, **Node 18+**, **Docker** (apenas PostgreSQL — o storage usa disco local por padrão).

```bash
# 1. Banco (única dependência obrigatória)
docker compose up -d postgres          # PostgreSQL 19 em localhost:5432 (imobi/***REMOVED***)

# 2. API — cria o banco se necessário, aplica migrations e semeia a demonstração
cd apps/api
dotnet run                              # http://localhost:5080 — docs interativas em /scalar/v1

# 3. Painel
cd apps/web
npm install
npm run dev                            # http://localhost:5173 (proxy /api → 5080)

# 4. Site público (Fase 3 — sistema distinto)
cd ../site
npm install
echo 'NEXT_PUBLIC_API_URL=http://localhost:5080' > .env.local
npm run dev                            # http://localhost:5175 (ou npm run build && npm start → :3000)
```

### Credenciais do seed (troque em produção!)

| Usuário | E-mail | Senha | Perfil |
|---|---|---|---|
| Administrador | admin@imobiliaria.local | `***REMOVED***` | Admin (tudo) |
| Ana Corretora | corretora@imobiliaria.local | `***REMOVED***` | Corretor (cadastros, contratos, documentos) |
| Carlos Financeiro | financeiro@imobiliaria.local | `***REMOVED***` | Financeiro (mensalidades, recibos) |

O seed cria também pessoas (2 proprietários, 2 locatários — um sem documentos, para demonstrar o bloqueio — e 1 fiador), 3 imóveis, 8 cláusulas padrão e um contrato ativo com mensalidades (1 paga, 1 atrasada).

### Produção — fail-fast de segurança

Em `Production` a API **não inicia** com o secret JWT padrão/vazio (`Jwt__Secret`, mínimo 32 chars) nem com a senha padrão do banco. Storage: `Storage__Provider=Minio` + credenciais. Ex.: rodando em container com TLS terminado em reverse proxy.

## Arquitetura (resumo — detalhes em `docs/requisitos.md`)

```
apps/
├── api/   .NET 10 — ASP.NET Core · EF Core 10 · Hangfire (jobs no PostgreSQL) · QuestPDF
│           Camadas: Domain (regras puras) · Data (EF) · Services (negócio) · Controllers (HTTP)
├── web/   React 18 + Vite + TypeScript + Ant Design · TanStack Query · axios
└── (futuro) site/  Next.js — sistema distinto, via API pública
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

## Roadmap

### Fase 2 — contratada
- **RF-PORT-01** Feeds XML: padrão Zap (Zap+VivaReal) e OLX com adaptadores isolados; imóvel locado sai do feed automaticamente.
- **RF-APIPUB-01** API pública v1 (token + rate limit): busca, ficha e POST de leads — o site **nunca** acessa o banco interno.
- **RF-LEAD-01** Pipeline de leads: origem rastreável, corretor responsável, histórico e conversão em inquilino.

### Fase 3 — contratada
- **RF-SITE-01** Site público Next.js (SSR/ISR) consumindo a API pública, com webhook de revalidação.

### Backlog inspirado no mercado (Kenlo, Jetimob, Imoview, Vista, Alugo, ProsperImob)
> Sugestões mapeadas a partir de comparativos públicos de sistemas brasileiros — a validar com o negócio:

1. **DIMOB e informes de rendimentos** — obrigação fiscal da imobiliária (Receita Federal) e informe de aluguéis para o IR do locador. *Sistemas maduros trazem nativo; alto valor, esforço médio.*
2. **Boletos/PIX com baixa automática** — gateways (Efí, PJBank) com conciliação. *Hoje a baixa é manual; mudaria o fluxo do financeiro.*
3. **Prestação de contas ao proprietário** — relatório mensal (receitas, taxas, repasse líquido) e repasse automático. *A imobiliária usa para fidelizar locadores.*
4. **Notificações (WhatsApp/e-mail)** — lembrete de vencimento, aviso de atraso e pendências documentais.
5. **Vistoria de entrada/saída** — laudo fotográfico anexado ao contrato.
6. **Controle de inadimplência ativo** — juros/multa moratória calculados e cobrança escalonada (a infra já existe: status Atrasado + regras no contrato).
7. **Índices automáticos (IBGE/FGV)** — busca do IPCA/IGP-M real na internet para o reajuste (hoje o percentual é digitado).
8. **OCR + leitura de documentos** — pré-preenchimento do cadastro a partir do RG/CNH enviados.

## Convenções do repositório

- **Conventional Commits** atômicos (`feat(api):`, `fix(web):`, `docs:`), histórico como auditoria.
- Monorepo simples: `apps/api` (.sln único) + `apps/web`; `site/` (Next.js) entrará na Fase 3.
- Pacotes pinados; migrations versionadas no repositório; seed idempotente.
