// Public site configuration (company + canonical URL). Server and client can import.

const env = (valor: string | undefined): string | undefined => valor?.trim() || undefined;

export const SITE_URL = (() => {
  const configurado = env(process.env.NEXT_PUBLIC_SITE_URL);
  const valor = configurado ?? 'http://localhost:5175';
  if (process.env.NODE_ENV === 'production' && valor.startsWith('http://localhost')) {
    console.error(
      configurado
        ? `[site] NEXT_PUBLIC_SITE_URL is "${valor}": canonical/OG/sitemap URLs point to localhost.`
        : '[site] NEXT_PUBLIC_SITE_URL is not set: canonical/OG/sitemap URLs point to localhost.'
    );
  }
  let fim = valor.length;
  while (fim > 0 && valor[fim - 1] === '/') fim--;
  return valor.slice(0, fim);
})();

export const EMPRESA = env(process.env.NEXT_PUBLIC_EMPRESA_NOME) ?? 'Imobiliária Horizonte';
export const TELEFONE = env(process.env.NEXT_PUBLIC_EMPRESA_TELEFONE) ?? '(11) 3333-0000';
export const EMAIL = env(process.env.NEXT_PUBLIC_EMPRESA_EMAIL) ?? 'contato@horizonteimoveis.com.br';
export const CRECI = env(process.env.NEXT_PUBLIC_EMPRESA_CRECI);
export const CNPJ = env(process.env.NEXT_PUBLIC_EMPRESA_CNPJ);

export const TITULO_PADRAO = `${EMPRESA} — Imóveis para alugar e comprar`;
export const DESCRICAO_PADRAO = `Imóveis para locação e venda em ${EMPRESA}: casas, apartamentos e comerciais. Fale com nossos corretores.`;
