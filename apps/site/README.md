# Site público — Imobi Manager (Fase 3)

Sistema **distinto** do painel interno (D6): consome exclusivamente a API pública v1
(`/api/publica/v1`), nunca o banco. Configure em `.env.local` (ou use o `.env` da
raiz com `scripts/dev-site.sh`):

```
NEXT_PUBLIC_API_URL=http://localhost:5080
NEXT_PUBLIC_API_TOKEN=        # gere com: openssl rand -hex 24 (mesmo ApiPublica__Token da API)
NEXT_PUBLIC_EMPRESA_NOME=Imobiliária Horizonte
NEXT_PUBLIC_EMPRESA_TELEFONE=(11) 3333-0000
NEXT_PUBLIC_EMPRESA_EMAIL=contato@horizonteimoveis.com.br
```

> Sem `NEXT_PUBLIC_API_TOKEN` o site não consulta a API (as páginas degradam para
> vazio). O token nunca tem valor padrão no código.

- `npm run dev` → http://localhost:5175
- `npm run build && npm start` → produção (ISR: fichas revalidam a cada 60s)
- Feeds dos portais continuam no backend: `/api/publica/v1/feeds/{zap|olx}?token=...`
