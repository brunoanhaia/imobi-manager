# Requisitos — Imobi Manager (sistema interno de gestão imobiliária)

> **Documento vivo.** Cada requisito tem critério de aceitação verificável e status.
> Regra de validação: toda implementação deve satisfazer o critério correspondente;
> toda mudança de comportamento deve atualizar este documento no mesmo commit
> (`feat: ... (atualiza docs/requisitos.md)`).

**Status:** ✅ implementado · 🔨 em progresso · 🔜 planejado

---

## Decisões de arquitetura (resumo — detalhes em docs/arquitetura.md)

| # | Decisão | Motivo |
|---|---------|--------|
| D1 | Backend **.NET 10** (ASP.NET Core + EF Core 10 + Hangfire + QuestPDF) | Correção do time: .NET 8 é EOL; cálculo financeiro com `decimal`; PDF nativo |
| D2 | Frontend interno: **React 19 + Vite + TS + Material UI 9** (React Hook Form) | SPA autenticada não precisa de SSR |
| D3 | **Uma imobiliária** (não SaaS multi-empresa) | Decisão de escopo inicial |
| D4 | Contratos: **PDF no sistema** via QuestPDF | Sem custo externo; assinatura eletrônica fica para fase futura |
| D5 | Documentos com **fluxo completo de análise cadastral** no MVP e **bloqueio** de contrato com pendência | Decisão explícita do cliente |
| D6 | Site público e sistema interno são **sistemas distintos** | Site jamais acessa o banco interno; integração só via API pública versionada (Fase 2/3) |
| D7 | Leads completos com pipeline (não só e-mail) | Decisão explícita do cliente |
| D8 | Portais: feed XML **padrão Zap** (Zap+VivaReal) e **OLX** | Fase 2, via adaptadores isolados por portal |
| D9 | Git + Conventional Commits + histórico atômico | Prática exigida pelo cliente |
| D10 | Documentação obrigatória: README + docs/ (requisitos, arquitetura, API) | Exigência do cliente |

---

## Módulo 1 — Autenticação e usuários

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-AUT-01 | Login por e-mail/senha retornando JWT | **Dado** credenciais válidas, **quando** `POST /api/auth/login`, **então** 200 com token + dados do usuário; credenciais inválidas → 401 genérico (não revela qual campo); e-mail malformado → 400 | ✅ |
| RF-AUT-02 | Senhas com BCrypt + 12–72 caracteres, maiúscula, minúscula, número e especial | Hash nunca persiste em texto puro; criação/alteração fora da política → 400; 5 falhas em janela de 15 min por (conta + IP) → 429 por 15 min a partir da 5ª falha; par bloqueado responde 429 antes de verificar a senha; a mesma conta de outro IP continua entrando | ✅ |
| RF-AUT-03 | Perfis: Admin, Corretor, Financeiro (RBAC por rota) | Matriz da tabela abaixo aplicada em **toda** rota; rota sem `[Authorize]` = bug | ✅ |
| RF-AUT-04 | Rate limiting no login | ≥10 tentativas/min por IP → 429 | ✅ |
| RF-AUT-05 | Revogação de JWT por versão + estado ativo | Token contém claim `ver` conferido com `Usuario.TokenVersion` e `Ativo` em toda requisição autenticada; troca de papel, senha ou desativação → 401; token sem `ver` → 401; único Admin ativo não pode ser rebaixado/desativado (409) | ✅ |

Limites HTTP: corpo padrão de 1 MB (64 MB nos uploads de fotos), `Cache-Control: no-store` em respostas autenticadas, CSP `default-src 'none'` em Production e headers `nosniff`/`DENY`/`no-referrer`. Atrás de proxy reverso, configure `ForwardedHeaders__KnownProxies__0` para confiar em `X-Forwarded-For`/`X-Forwarded-Proto`.

Matriz RBAC (rota → perfis permitidos):

| Recurso | Admin | Corretor | Financeiro |
|---------|:-----:|:--------:|:----------:|
| Pessoas (CRUD) | ✅ | ✅ | leitura |
| Imóveis (CRUD + fotos) | ✅ | ✅ | leitura |
| Documentos (upload/análise/download) | ✅ | ✅ | ❌ |
| Contratos (criar/encerrar/renovar/reajustar/PDF) | ✅ | ✅ | leitura |
| Mensalidades (baixa/estorno/recibo) | ✅ | ❌ | ✅ |
| Dashboard | ✅ | ✅ | ✅ |
| Cláusulas (escrita) | ✅ | ❌ | ❌ |
| Usuários | ✅ | ❌ | ❌ |
| Hangfire dashboard | ✅ | ❌ | ❌ |

## Módulo 2 — Pessoas

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-PESS-01 | CRUD PF/PJ com papéis acumuláveis (proprietário, locatário, fiador, corretor) | Uma pessoa pode ter N papéis simultâneos | ✅ |
| RF-PESS-02 | CPF/CNPJ validados (dígitos verificadores) | CPF inválido → 400 apontando o campo; armazenado só com dígitos | ✅ |
| RF-PESS-03 | Exclusão lógica bloqueada em contrato ativo | **Dado** pessoa parte de contrato Ativo, **quando** `DELETE`, **então** 409 | ✅ |
| RF-PESS-04 | Busca por nome/documento/e-mail + filtro por papel + paginação | Paginação cap 100/página | ✅ |

## Módulo 3 — Imóveis

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-IMO-01 | CRUD com endereço, características, finalidade (**Locação, Venda ou Ambas**), aluguel, venda, condomínio, IPTU e taxa de administração % | Locação exige aluguel > 0; Venda/Ambas exigem preço de venda > 0; taxa 0–100% | ✅ |
| RF-IMO-02 | Código sequencial único (`IM-00001`) | Gerado pelo sistema, não editável | ✅ |
| RF-IMO-03 | Fotos: múltiplas, 1 capa, ordenadas | JPG/PNG/WEBP ≤ 8 MB cada; primeira foto vira capa; remoção da capa promove a próxima | ✅ |
| RF-IMO-04 | Status: Disponível, Locado, Reservado, Inativo | Imóvel só entra em contrato de locação se Disponível **e** finalidade Locação/Ambas; Locado ao criar contrato; Disponível ao encerrar | ✅ |
| RF-IMO-05 | Contrato de locação **bloqueia** imóvel só-venda | **Dado** imóvel com finalidade Venda, **quando** POST /api/contratos, **então** 409 "disponível apenas para venda" | ✅ |
| RF-IMO-06 | Feeds VRSync respeitam a finalidade | Ambas → `TransactionType Rent|Sale` com `RentalPrice` **e** `SalePrice`; Venda → `Sale` + `SalePrice` apenas | ✅ |
| RF-IMO-07 | API pública v1 filtra por interesse: "alugar" inclui Ambas, "comprar" inclui Ambas | `?finalidade=locacao` exclui venda-only; `?finalidade=venda` exclui locação-only; ficha omite preço não aplicável (null) | ✅ |

## Módulo 4 — Documentos e análise cadastral (bloqueio)

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-DOC-01 | Catálogo de tipos: RG, CNH, CPF, comprovante residência, comprovante renda, holerite, contrato de trabalho, IPTU, matrícula, outro | Upload aceita qualquer tipo do catálogo | ✅ |
| RF-DOC-02 | Checklist por papel: locatário e fiador exigem identidade (RG **ou** CNH), CPF, comprovante residência, comprovante renda | Checklist da pessoa lista cada tipo com exigido/status/pendência | ✅ |
| RF-DOC-03 | Upload: PDF/JPG/PNG ≤ 15 MB | Extensão fora → 400; arquivo vazio → 400 | ✅ |
| RF-DOC-04 | Fluxo de análise: EmAnálise → Aprovado/Rejeitado, com observação e auditor de quem analisou | Aprovado não volta atrás (re-análise só de EmAnálise/Rejeitado) | ✅ |
| RF-DOC-05 | Validade com vencimento (comprovantes) | **Dado** doc aprovado com validade < data de referência, **então** conta como pendência | ✅ |
| RF-DOC-06 | Auditoria LGPD de download | Toda baixa registra usuário, ação e data em `documento_acessos` | ✅ |
| RF-DOC-07 | Pendência = tipo exigido sem versão aprovada e válida | Identidade satisfeita com RG **ou** CNH aprovado | ✅ |

## Módulo 5 — Contratos de locação (coração do MVP)

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-CONT-01 | Criação exige: imóvel Disponível, ≥1 locatário, datas coerentes (prazo ≥ 1 mês), dia de vencimento 1–28 | Violação → 400 com campo indicado | ✅ |
| RF-CONT-02 | **Bloqueio documental**: contrato não é gerado com pendência de locatário/fiador na data de início | **Dado** pendência, **quando** `POST /api/contratos`, **então** 400 com `errors.pendencias` listando pessoa e tipos faltantes | ✅ |
| RF-CONT-03 | Garantia consistente: Fiador → ≥1 fiador na partes; Caução → valor > 0; Seguro-fiança → seguradora informada | Violação → 400 | ✅ |
| RF-CONT-04 | Número sequencial `CT-AAAA-0001` único | Gerado pelo sistema | ✅ |
| RF-CONT-05 | PDF conforme Lei 8.245/91: qualificação das partes, objeto, valor/pagamento, encargos, reajuste, garantia, duração/prorrogação (art. 47), rescisão/multa, cláusulas da biblioteca + extras, assinaturas | PDF paginado com numeração; texto consolidado imutável após criação | ✅ |
| RF-CONT-06 | Mensalidades geradas na criação para toda a vigência, **prorata die**: 1ª parcela proporcional quando início não é dia 1 (dias de uso ÷ dias do mês) e última proporcional quando o fim não é o último dia do mês — a soma das cobranças é exatamente o prazo × aluguel | Contrato 05/10/2026→04/10/2027, aluguel 2.500: cobranças = 2.177,42 + 11 × 2.500 + 322,58 = 30.000,00; competência única por contrato | ✅ |
| RF-CONT-07 | Encerramento: antecipado → Rescindido com multa = aluguel × min(meses vincendos, aluguéis de multa); no fim → Encerrado sem multa. Mensalidades pendentes futuras canceladas; imóvel volta a Disponível | **Dado** rescisão a 6 meses do fim com multa de 3 aluguéis, **então** multa = 3 × aluguel vigente | ✅ |
| RF-CONT-08 | Renovação estende vigência, gera mensalidades dos novos meses e opcionalmente atualiza valor de pendentes | Nova data fim ≤ atual → 400 | ✅ |
| RF-CONT-09 | Reajuste aplica % ao aluguel e às mensalidades pendentes a partir da competência, com histórico auditável | Reajuste retroativo sobre mês pago → 409; % fora de 0,01–50 → 400 | ✅ |

## Módulo 6 — Financeiro

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-FIN-01 | Lista com filtros: status, competência, janela de vencimento, contrato; paginação | Combinação de filtros funciona em conjunto | ✅ |
| RF-FIN-02 | Baixa: data (≤ hoje), valor (default total), forma; estorno restaura Pendente/Atrasado | Baixar 2× → 409; data futura → 400 | ✅ |
| RF-FIN-03 | Recibo em PDF com valores discriminados, partes e imóvel | Disponível só após pagamento | ✅ |
| RF-FIN-04 | Repasse líquido ao proprietário = aluguel × (1 − taxa adm %) | Exposto em toda mensalidade | ✅ |
| RF-FIN-05 | Job diário: pendentes vencidas → Atrasadas; job diário: contratos com vigência esgotada → Encerrados + imóvel Disponível | Idempotente; sem Redis (Hangfire no PostgreSQL); agendamento verificado no dashboard | ✅* |

## Módulo 7 — Dashboard

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-DASH-01 | Visão geral: imóveis disponíveis/locados, contratos ativos, receita prevista do mês, arrecadado no mês, a vencer (30 d), vencidas | Valores conferem com financeiro | ✅ |
| RF-DASH-02 | Listas: próximas mensalidades, contratos expirando em 90 d, pendências documentais | Pendências por pessoa com tipos faltantes | ✅ |
| RF-DASH-03 | Arrecadação dos últimos 6 meses por competência | 6 pontos sempre (meses sem pagamento = 0) | ✅ |

## Módulo 8 — Cláusulas

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-CLAUS-01 | Biblioteca CRUD (Admin), cláusula versionada (Versao++), desativação no lugar de exclusão | Cláusula usada em contrato não é alterada retroativamente (texto consolidado no contrato) | ✅ |

## Não-funcionais

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RNF-SEG-01 | JWT HS256 com secret ≥ 32 caracteres; cada requisição autenticada valida `ver` + `Ativo` contra `Usuario` (uma leitura por requisição); fail-fast sem `Jwt__Secret`, `ApiPublica__Token`, `ApiPublica__TokenFeeds` ou `ConnectionStrings__Database` (em Production, obrigatoriamente via ambiente) | Startup quebra com mensagem clara; token revogado ou sem `ver` → 401 | ✅ |
| RNF-SEG-02 | Rate limiting global + login reforçado | 429 conforme RF-AUT-04 | ✅ |
| RNF-SEG-03 | Uploads: whitelist de extensão, tamanho, limites multipart explícitos, nome sanitizado em `Content-Disposition` | Header injection impossível | ✅ |
| RNF-SEG-04 | Path traversal bloqueado no storage | `..` em chave → 400 | ✅ |
| RNF-SEG-05 | CORS restrito a origens conhecidas | Sem `AllowAnyOrigin` | ✅ |
| RNF-SEG-06 | **Nenhum segredo versionado**: senhas, tokens, chaves e credenciais apenas em variáveis de ambiente (`.env` ignorado; `.env.example` sem valores) | `git grep` não encontra segredos; startup sem `.env` falha com instrução; seed lê `Seed__*` | ✅ |
| RNF-LGPD-01 | Dados sensíveis (RG/CPF/renda) com RBAC + trilha de auditoria de acesso | RF-DOC-06 | ✅ |
| RNF-API-01 | Erros sempre em `ProblemDetails` (RFC 7807) com `errors` extensível | Frontend trata erros de um único formato | ✅ |
| RNF-API-02 | Enums serializados como string; datas ISO `yyyy-MM-dd`; decimais com 2 casas | Contrato estável para o frontend | ✅ |
| RNF-INFRA-01 | PostgreSQL via EF Core migrations; banco criado automaticamente se inexistente **apenas em Development/Testing** (produção: migrations + usuário sem privilégio de `CREATE DATABASE`) | `docker compose up` + `dotnet run` funciona; produção não exige superusuário | ✅ |
| RNF-INFRA-02 | Seed idempotente de demonstração (usuários, pessoas, imóveis, cláusulas, contrato exemplo) restrito a `Development`/`Testing`; em produção o admin inicial vem de `Bootstrap__AdminEmail`/`Bootstrap__AdminPassword` | Rodar 2× não duplica; banco novo de produção fica sem dados fictícios | ✅ |
| RNF-TEST-01 | Suíte automatizada: regras unitárias + fluxos E2E com PostgreSQL efêmero por classe; CI roda tudo a cada push | `dotnet test` verde (57 testes); CI em `.github/workflows/ci.yml` | ✅ |
| RNF-DEV-01 | Conventional Commits atômicos; README + docs obrigatórios | Histórico do git como auditoria | ✅ |

## Fase 2 — implementada e validada (03/12/2026)

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-PORT-01 | Feed XML padrão **VRSync** (Grupo OLX) com adaptadores isolados por portal: `/api/publica/v1/feeds/zap` (Zap+VivaReal) e `/feeds/olx`; flags independentes por imóvel | Imóvel Locado sai automaticamente do feed; sem token → 401; portal inválido → 400 | ✅ |
| RF-PORT-02 | Anúncio por imóvel: título e texto próprios (fallback para a descrição) + fotos com URL pública autenticada por token | Feed contém ListingID, valores, localização e fotos | ✅ |
| RF-APIPUB-01 | API pública v1 com tokens separados por escopo (`ApiPublica__Token` do site, só no header `X-Api-Token`, server-side; `ApiPublica__TokenFeeds` dos portais, header ou query, só em feeds/fotos), comparação em tempo constante, rate limit 60/min (5/min em POST de leads e 20/min em feeds), cache de 60s: busca com filtros, ficha, fotos, POST de leads — **o site nunca acessa o banco** | Sem dados internos nas respostas (sem proprietário/taxas/endereço); imóvel não publicado → 404; fail-fast sem token configurado | ✅ |
| RF-LEAD-01 | Pipeline de leads: origem rastreável (site/zap/vivaReal/olx/manual), corretor responsável (validado Admin/Corretor), status (novo→em atendimento→visita→convertido/perdido), histórico de interações auditável | Interação move "novo"→"em atendimento"; mudanças registradas no histórico; dashboard conta leads novos | ✅ |

## Fase 3 — implementada e validada (03/12/2026)

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-SITE-01 | Site público **Next.js 15** (App Router) consumindo exclusivamente a API pública v1 (D6): home com destaques, busca com filtros (form nativo, sem JS obrigatório), ficha com galeria/resumo/formulário, SEO com metadata dinâmica e ISR de 60s; degrada sem erro quando a API está fora | Ficha serve título/preço reais; sem token a API responde 401; imóvel não publicado → 404 | ✅ |
| RF-SITE-02 | Formulário de interesse → `POST /leads` com origem rastreável "site"; CORS da API libera a origem do site (config `Cors:Origens`) | Envio pelo navegador entrega o lead no pipeline interno do painel (validado E2E) | ✅ |
| RF-SITE-03 | Fotos do site via endpoint público por token (crawlers dos portais usam as mesmas URLs dos feeds) | Ficha exibe galeria; feed VRSync referencia as mesmas URLs | ✅ |

## Módulo 9 — Suporte mobile (implementado em 03/12/2026; validação em device real pendente)

> Contexto: corretores operam em campo (visitas, vistorias, fotos) e a maioria dos
> visitantes do site navega pelo celular. Dois sistemas, necessidades distintas.
>
> **Legenda:** ✅ implementado e validado em Chromium (360 e 768 px) · 🔶 implementado, validação em iOS/Android real pendente.

### 9.1 — Site público (crítico: a maior parte do tráfego de portais e anúncios vem de mobile)

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-MOB-SITE-01 | **Layout responsivo mobile-first**: home, busca e ficha plenamente usáveis em ≥ 360 px de largura, sem zoom horizontal | Ficha consultada em emulador 360×640 sem rolagem horizontal; grade vira coluna única | ✅ |
| RF-MOB-SITE-02 | **Fotos otimizadas para rede móvel**: carregamento tardio (lazy) e prioridade da capa no LCP | First Load ≤ 250 KB em 4G simulado; capa carrega antes do restante da galeria | 🔶 atributos `loading`/`fetchPriority` e dimensões implementados; orçamento de rede a medir com fotos reais |
| RF-MOB-SITE-03 | **Formulário de interesse com teclado correto**: `type=email`, `type=tel` e alvos de toque ≥ 44 px | Em device: campo e-mail abre teclado de e-mail; telefone abre teclado numérico; botão clicável com o dedo sem erro | ✅ (`type`, `inputMode`, `autoComplete` e alvos de 44 px verificados no DOM) |
| RF-MOB-SITE-04 | **Ficha com dados críticos acima da dobra** em telas pequenas: preço, badge de finalidade, CTA de interesse e telefone da imobiliária visíveis sem rolar | Emulador 360×640: os 4 elementos visíveis no primeiro viewport | ✅ |
| RF-MOB-SITE-05 | **Busca operável com uma mão**: filtros colapsáveis, envio por botão fixo de fácil alcance | Filtros abrem/fecham com toque; busca completa sem rolar a página | ✅ (`<details>` nativo; abrir/fechar verificado) |
| RNF-MOB-SITE-01 | Testado nos navegadores móveis reais: iOS Safari e Android Chrome | Página renderizada sem erros de console nos dois; validação visual por screenshot em 2 tamanhos (360 e 768) | 🔶 Chromium 360/768 sem erros; falta device real |

### 9.2 — Painel interno (corretor em campo: o que realmente precisa do celular)

| ID | Requisito | Critério de aceitação | Status |
|----|-----------|----------------------|--------|
| RF-MOB-PAINEL-01 | **Navegação responsiva**: menu lateral colapsa em drawer em telas ≤ 768 px; usuário desloga sem zoom | Login → dashboard → qualquer seção navegável em 360 px | ✅ |
| RF-MOB-PAINEL-02 | **Tabelas responsivas**: em telas pequenas, a linha vira cartão expandidível (colunas críticas visíveis, resto em expansão) — imóveis, mensalidades, leads, contratos | Em 360 px a tabela de mensalidades mostra contrato/valor/vencimento + ações sem rolar horizontal | ✅ (todas as listas e o dashboard; 12 rotas sem overflow em 360 px) |
| RF-MOB-PAINEL-03 | **Fotos direto da câmera**: upload nos imóveis e vistorias abre a câmera (`capture="environment"`), além da galeria | Em device real: botão de foto abre câmera; foto anexa ao laudo sem passos extras | 🔶 `capture="environment"` e `accept="image/*"` configurados; falta device real |
| RF-MOB-PAINEL-04 | **Vistoria completa em campo**: agendar, fotografar cada ambiente, marcar como realizada e baixar o laudo PDF — tudo pelo celular | Fluxo ponta a ponta executado em device/emulador sem desktop | ✅ emulador: modal, ambientes, fotos, realizada e laudo acessíveis; 🔶 câmera real pendente |
| RF-MOB-PAINEL-05 | **Wizard de contrato adaptado**: etapas compactas com validação por passo, seletores com teclado apropriado (`inputmode` numérico para valores) | Wizard concluído em 360 px sem zoom; campo de valor abre teclado numérico | ✅ (`inputMode` decimal/numeric; campos em 1 coluna) |
| RF-MOB-PAINEL-06 | **Pendências visíveis em campo**: dashboard e checklist documental legíveis no celular (o corretor cobrou os documentos na visita) | Checklist com status/pendências operável em 360 px, incluindo aprovar/rejeitar | ✅ |
| RNF-MOB-PAINEL-01 | **Sem dependência de hover**: toda ação utilizável por toque (tooltips viram ícone de info ou texto) | Auditoria de componentes: nenhuma ação exclusiva de mouse | ✅ |
| RNF-MOB-PAINEL-02 | Breakpoints consistentes (MUI): formulários de 1 coluna ≤ 768 px, botões de ação com altura ≥ 40 px | Formulário de imóvel aberto em 360 px sem zoom | ✅ |

### 9.3 — Decisões de negócio (03/12/2026)

| # | Decisão | Aplicação |
|---|---------|-----------|
| D-MOB-01 | **Tarefas de campo** priorizadas (vistorias, fotos, leads, consulta, checklist); financeiro/contratos também herdaram o layout em cartões, mas sem promessa de paridade total | Escopo desta entrega |
| D-MOB-02 | **PWA do site adiado** — responsivo atende agora; manifest + service worker ficam para uma próxima rodada | Não implementado |
| D-MOB-03 | **PWA do painel adiado** — offline-first no módulo de vistoria somente se o campo demandar | Não implementado |
| D-MOB-04 | **Sem app nativo** — responsivo cobre o cenário atual; reavaliar apenas com necessidade de hardware (GPS/assinatura) | Não implementado |

## Backlog inspirado em sistemas de mercado — **validado pelo cliente (03/12/2026)**

> Pesquisa de comparativos públicos (Kenlo, Jetimob, Imoview, Vista, Alugo, ProsperImob e similares).
> Sequência acordada para implementação **após a Fase 2**: B3 → B6 → B4 → B2 → B5 → B7 → B1 → B8.

| # | Feature | Origem de mercado | Prioridade sugerida |
|---|---------|-------------------|---------------------|
| B1 | **DIMOB + informe de rendimentos do locador** (obrigação fiscal Receita Federal) | Imoview, Vista, Dommus | Alta — compliance |
| B2 | Boletos/PIX com baixa automática (Efí, PJBank) | Alugo, Gestor Imobiliária | Alta — muda o fluxo do financeiro |
| B3 | Prestação de contas mensal ao proprietário + repasse automático | Kenlo, Jetimob | ✅ implementado (PDF por competência/proprietário) |
| B4 | Notificações WhatsApp/e-mail (vencimento, atraso, pendências) | Jetimob, ImobiHub | ✅ e-mail implementado (SMTP configurável, job 08:00 + disparo manual); WhatsApp aguarda provedor |
| B5 | Vistoria de entrada/saída com laudo fotográfico | Imoview, ProsperImob | ✅ implementado (laudo com ambientes, fotos e PDF) |
| B6 | Inadimplência ativa (juros/multa moratória calculados + cobrança escalonada) | Gestor Imobiliária | ✅ implementado (mora em toda atrasada e na prestação) |
| B7 | Índices IBGE/FGV automáticos para reajuste | Kenlo, iMovi | ✅ IPCA via API v3 do IBGE (composição 12m) com botão de sugestão e degradação manual; IGP-M sem API pública oficial → manual documentado |
| B8 | OCR de documentos (pré-preenchimento do cadastro) | Jetimob | Aguarda escolha do provedor (custo/precisão) |

**Dependem de decisão externa do negócio:**

- **B1 (DIMOB)** — o **arquivo DIMOB** exige validação do layout oficial vigente da Receita Federal com o contador. A parte informativa está pronta: **informe de rendimentos ao locador** (PDF por proprietário/ano-calendário, `GET /api/informes`) com aluguéis brutos, encargos de terceiros, taxa retida e líquido.
- **B2 (boletos/PIX automáticos)** — arquitetura pronta e funcionando: `POST /api/mensalidades/{id}/cobranca` emite **boleto (linha 47 posições) ou PIX**, acompanha a baixa/estorno automaticamente e registra histórico. Com o gateway inativo as emissões são **simuladas e marcadas como tal** (`Boletos:Ativo=true` + credenciais ativa a produção; provedores reais como Efí/PJBank aguardam credenciamento).
- **B8 (OCR)** — abstração e endpoint prontos (`POST /api/documentos/{id}/ocr`), com 501 honesto enquanto não houver provedor — nenhum dado é inventado; o fluxo manual segue sendo o oficial.

\* ✅\* = agendamento verificado no dashboard do Hangfire; o disparo diário (06:00) ocorrerá em operação contínua.

## Rastreio de issues no GitHub (criadas em 03/12/2026)

Todo trabalho pendente vive como issue em [brunoanhaia/imobi-manager](https://github.com/brunoanhaia/imobi-manager/issues) — este documento continua sendo a fonte dos requisitos e a issue é o item acionável.

| Issue | Título | Referência neste documento |
|-------|--------|----------------------------|
| [#2](https://github.com/brunoanhaia/imobi-manager/issues/2) | Mobile: site público responsivo (mobile-first) | RF-MOB-SITE-01..05, RNF-MOB-SITE-01 |
| [#3](https://github.com/brunoanhaia/imobi-manager/issues/3) | Mobile: painel operável para corretores em campo | RF-MOB-PAINEL-01..06, RNF-MOB-PAINEL-01..02 |
| [#4](https://github.com/brunoanhaia/imobi-manager/issues/4) | Decisões de produto mobile (paridade × campo, PWA, nativo) | D-MOB-01..04 |
| [#5](https://github.com/brunoanhaia/imobi-manager/issues/5) | DIMOB: arquivo de declaração fiscal anual | B1 (bloqueado-externo) |
| [#6](https://github.com/brunoanhaia/imobi-manager/issues/6) | Ativar gateway real de boletos/PIX | B2 (bloqueado-externo) |
| [#7](https://github.com/brunoanhaia/imobi-manager/issues/7) | OCR de documentos para pré-preenchimento | B8 (bloqueado-externo) |
| [#8](https://github.com/brunoanhaia/imobi-manager/issues/8) | Notificações WhatsApp | B4 (parte pendente) |
| [#9](https://github.com/brunoanhaia/imobi-manager/issues/9) | Validar schema VRSync no onboarding dos portais | Fase 2 — feeds |
| [#10](https://github.com/brunoanhaia/imobi-manager/issues/10) | Dívida técnica e melhorias de infraestrutura | Transversal (não bloqueia operação) |

> Convenção: issues com label `bloqueado-externo` dependem de decisão/credencial de terceiros e não avançam sem o insumo listado no corpo da issue. Issues com label `mobile` aguardam as respostas de #4 antes de entrar em execução.
