# Site público — Imobi Manager (Fase 3)

Sistema **distinto** do painel interno (D6): consome exclusivamente a API pública v1
(`/api/publica/v1`), nunca o banco. Configure em `.env.local` (ou use o `.env` da
raiz com `scripts/dev-site.sh`):

```
API_INTERNAL_URL=http://localhost:5080   # server-only (em containers: URL interna da API)
API_TOKEN=                    # server-only; gere com: openssl rand -hex 24 (mesmo ApiPublica__Token da API)
NEXT_PUBLIC_SITE_URL=http://localhost:5175  # URL canônica (OpenGraph/sitemap/robots)
NEXT_PUBLIC_EMPRESA_NOME=Imobiliária Horizonte
NEXT_PUBLIC_EMPRESA_TELEFONE=(11) 3333-0000
NEXT_PUBLIC_EMPRESA_EMAIL=contato@horizonteimoveis.com.br
NEXT_PUBLIC_EMPRESA_CRECI=    # opcional; omitido do rodapé se vazio
NEXT_PUBLIC_EMPRESA_CNPJ=     # opcional; omitido do rodapé se vazio
```

> Sem `API_TOKEN` o site não consulta a API (as páginas degradam para vazio em dev/CI; em produção configure o token). O token
> nunca tem valor padrão no código e fica só no servidor: as chamadas à API usam o
> header `X-Api-Token`, e o navegador só conversa com os Route Handlers do próprio
> site (`/api/fotos/[id]` e `/api/leads`). Os feeds dos portais usam outro token
> (`ApiPublica__TokenFeeds`), separado do token do site.

- `npm run dev` → http://localhost:5175
- `npm run build && npm start` → produção (ISR: fichas revalidam a cada 60s)
- Feeds dos portais continuam no backend: `/api/publica/v1/feeds/{zap|olx}?token=...` (token de feeds)
