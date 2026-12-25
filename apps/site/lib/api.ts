// Public API v1 client (RF-APIPUB-01) — the site never accesses the internal DB (D6).
// Server-only: the browser never receives the token; photos and leads go through
// the site's own Route Handlers.
import { cache } from 'react';

const semBarraFinal = (valor: string): string => {
  let fim = valor.length;
  while (fim > 0 && valor[fim - 1] === '/') fim--;
  return valor.slice(0, fim);
};
const BASE = semBarraFinal(process.env.API_INTERNAL_URL ?? process.env.NEXT_PUBLIC_API_URL ?? 'http://localhost:5080');
const TIMEOUT_MS = 8_000;

export class ApiError extends Error {
  readonly status?: number;
  constructor(message: string, status?: number) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

/** Site token (server-only) configured per environment — never hardcoded in the repository. */
export function cabecalhoApiPublica(): Record<string, string> {
  const token = process.env.API_TOKEN?.trim();
  if (!token) {
    throw new ApiError(
      'API_TOKEN is not configured. Copy .env.example to .env and set the public API token.',
      503
    );
  }
  return { 'X-Api-Token': token };
}

export function urlApiPublica(
  caminho: string,
  parametros: Record<string, string | number | undefined> = {}
): string {
  const caminhoNormalizado = caminho.startsWith('/') ? caminho : `/${caminho}`;
  const url = new URL(`${BASE}/api/publica/v1` + caminhoNormalizado);
  for (const [nome, valor] of Object.entries(parametros)) {
    if (valor !== undefined && valor !== '') url.searchParams.set(nome, String(valor));
  }
  return url.toString();
}

export interface ImovelResumo {
  id: number;
  codigo: string;
  titulo: string;
  tipo: string;
  finalidade: string;
  bairro: string;
  cidade: string;
  uf: string;
  quartos: number;
  banheiros: number;
  vagas: number;
  areaUtil: number | null;
  valorAluguel: number | null;
  valorVenda: number | null;
  valorCondominio: number;
  valorIptu: number;
  fotoCapaId: number | null;
}

export interface ImovelDetalhe extends ImovelResumo {
  descricao: string;
  condominioNome: string | null;
  areaTotal: number | null;
  fotoIds: number[];
}

export interface Paged<T> {
  items: T[];
  pagina: number;
  tamanhoPagina: number;
  total: number;
}

export interface Filtros {
  search?: string;
  tipo?: string;
  finalidade?: string;
  valorAluguelDe?: string;
  valorAluguelAte?: string;
  valorVendaDe?: string;
  valorVendaAte?: string;
  quartosMin?: string;
  pagina?: number;
  tamanho?: number;
}

function limpar(filtros: Filtros): Record<string, string> {
  const tamanho = filtros.tamanho && filtros.tamanho > 0 && filtros.tamanho <= 100 ? filtros.tamanho : 12;
  const query: Record<string, string> = { tamanho: String(tamanho) };
  if (filtros.search) query.search = filtros.search;
  if (filtros.tipo) query.tipo = filtros.tipo;
  if (filtros.finalidade) query.finalidade = filtros.finalidade;
  if (filtros.valorAluguelDe) query.valorAluguelDe = filtros.valorAluguelDe;
  if (filtros.valorAluguelAte) query.valorAluguelAte = filtros.valorAluguelAte;
  if (filtros.valorVendaDe) query.valorVendaDe = filtros.valorVendaDe;
  if (filtros.valorVendaAte) query.valorVendaAte = filtros.valorVendaAte;
  if (filtros.quartosMin) query.quartosMin = filtros.quartosMin;
  if (filtros.pagina && filtros.pagina > 1) query.pagina = String(filtros.pagina);
  return query;
}

const VAZIO: Paged<ImovelResumo> = { items: [], pagina: 1, tamanhoPagina: 12, total: 0 };

async function chamarApi(
  caminho: string,
  parametros: Record<string, string | number | undefined> = {},
  revalidate = 60
): Promise<Response> {
  const url = urlApiPublica(caminho, parametros);
  const headers = cabecalhoApiPublica();
  try {
    return await fetch(url, {
      headers,
      signal: AbortSignal.timeout(TIMEOUT_MS),
      next: { revalidate },
    });
  } catch (error_) {
    console.error(`[site] public API ${caminho}: request failed`, error_);
    throw new ApiError('Public API unavailable.', 503);
  }
}

async function lerJson<T>(resposta: Response, contexto: string): Promise<T> {
  try {
    return (await resposta.json()) as T;
  } catch (error_) {
    console.error(`[site] ${contexto}: response is not JSON`, error_);
    throw new ApiError('Invalid public API response.', 502);
  }
}

export async function listarImoveis(
  filtros: Filtros = {},
  revalidate = 60
): Promise<Paged<ImovelResumo>> {
  // Without a configured token (e.g. CI build) the catalogue degrades to empty; real
  // API failures (5xx/network) are NOT masked as an empty catalogue at runtime.
  if (!process.env.API_TOKEN?.trim()) {
    console.warn('[site] API_TOKEN missing: empty catalogue (pages degrade without calling the API).');
    return VAZIO;
  }
  try {
    const resposta = await chamarApi('/imoveis', limpar(filtros), revalidate);
    if (!resposta.ok) {
      const corpo = await resposta.text().catch(() => '');
      console.error(`[site] listarImoveis: API responded ${resposta.status}: ${corpo.slice(0, 300)}`);
      throw new ApiError('Could not load properties.', resposta.status);
    }
    return await lerJson<Paged<ImovelResumo>>(resposta, 'listarImoveis');
  } catch (error_) {
    // `next build` must not fail just because the API is unreachable while prerendering.
    if (process.env.NEXT_PHASE !== 'phase-production-build') throw error_;
    console.error('[site] listarImoveis: API unavailable during build; emitting empty catalogue', error_);
    return VAZIO;
  }
}

/** Only 404 maps to null; network errors, timeouts, 401, 429 and 5xx throw (error.tsx). */
export const obterImovel = cache(async (id: number): Promise<ImovelDetalhe | null> => {
  if (!Number.isSafeInteger(id) || id <= 0 || id > 2_147_483_647) return null;
  const resposta = await chamarApi(`/imoveis/${id}`);
  if (resposta.status === 404) return null;
  if (!resposta.ok) {
    const corpo = await resposta.text().catch(() => '');
    console.error(`[site] obterImovel(${id}): API responded ${resposta.status}: ${corpo.slice(0, 300)}`);
    throw new ApiError('Could not load the property.', resposta.status);
  }
  return lerJson<ImovelDetalhe>(resposta, `obterImovel(${id})`);
});

/** Public photo URL served by the site's same-origin proxy (the token stays on the server). */
export function fotoUrl(fotoId: number): string {
  return `/api/fotos/${fotoId}`;
}

export const brl = (v: number) =>
  v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

export const FINALIDADE_LABEL: Record<string, string> = {
  locacao: 'Para alugar',
  venda: 'Para vender',
  ambas: 'Alugar ou comprar',
};

/** Preço principal do card: venda quando houver, senão aluguel com sufixo /mês. */
export function precoPrincipal(i: { finalidade: string; valorAluguel: number | null; valorVenda: number | null }) {
  if (i.finalidade !== 'locacao' && i.valorVenda != null && i.valorVenda > 0) {
    return { valor: brl(i.valorVenda), sufixo: '' };
  }
  if (i.valorAluguel != null && i.valorAluguel > 0) {
    return { valor: brl(i.valorAluguel), sufixo: '/mês' };
  }
  return { valor: 'Consulte', sufixo: '' };
}

export const TIPO_LABEL: Record<string, string> = {
  apartamento: 'Apartamento',
  casa: 'Casa',
  salaComercial: 'Sala comercial',
  loja: 'Loja',
  galpao: 'Galpão',
  terreno: 'Terreno',
  rural: 'Rural',
};
