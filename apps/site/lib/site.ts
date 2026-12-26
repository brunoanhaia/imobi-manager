// Public site configuration (company + canonical URL).
// Reads non-NEXT_PUBLIC_ runtime env vars first (so a single pre-built Docker
// image can serve any domain/company) and falls back to NEXT_PUBLIC_* for local dev.

const env = (valor: string | undefined): string | undefined => valor?.trim() || undefined;

let warnedLocalhost = false;

export interface SiteConfig {
  siteUrl: string;
  empresa: string;
  telefone: string;
  email: string;
  creci?: string;
  cnpj?: string;
  tituloPadrao: string;
  descricaoPadrao: string;
}

export function getSiteConfig(): SiteConfig {
  const configured = env(process.env.SITE_URL) ?? env(process.env.NEXT_PUBLIC_SITE_URL);
  const rawUrl = configured ?? 'http://localhost:5175';
  if (
    process.env.NODE_ENV === 'production' &&
    process.env.NEXT_PHASE !== 'phase-production-build' &&
    rawUrl.startsWith('http://localhost') &&
    !warnedLocalhost
  ) {
    warnedLocalhost = true;
    console.error(
      configured
        ? `[site] SITE_URL / NEXT_PUBLIC_SITE_URL is "${rawUrl}": canonical/OG/sitemap URLs point to localhost.`
        : '[site] SITE_URL / NEXT_PUBLIC_SITE_URL is not set: canonical/OG/sitemap URLs point to localhost.'
    );
  }
  let end = rawUrl.length;
  while (end > 0 && rawUrl[end - 1] === '/') end--;
  const siteUrl = rawUrl.slice(0, end);

  const empresa = env(process.env.EMPRESA_NOME) ?? env(process.env.NEXT_PUBLIC_EMPRESA_NOME) ?? 'Imobiliária Horizonte';
  const telefone = env(process.env.EMPRESA_TELEFONE) ?? env(process.env.NEXT_PUBLIC_EMPRESA_TELEFONE) ?? '(11) 3333-0000';
  const email = env(process.env.EMPRESA_EMAIL) ?? env(process.env.NEXT_PUBLIC_EMPRESA_EMAIL) ?? 'contato@horizonteimoveis.com.br';
  const creci = env(process.env.EMPRESA_CRECI) ?? env(process.env.NEXT_PUBLIC_EMPRESA_CRECI);
  const cnpj = env(process.env.EMPRESA_CNPJ) ?? env(process.env.NEXT_PUBLIC_EMPRESA_CNPJ);

  return {
    siteUrl,
    empresa,
    telefone,
    email,
    creci,
    cnpj,
    tituloPadrao: `${empresa} — Imóveis para alugar e comprar`,
    descricaoPadrao: `Imóveis para locação e venda em ${empresa}: casas, apartamentos e comerciais. Fale com nossos corretores.`,
  };
}
