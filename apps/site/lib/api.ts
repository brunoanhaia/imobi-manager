// Cliente da API pública v1 (RF-APIPUB-01) — o site nunca acessa o banco interno (D6).
// Uso somente no servidor: o navegador nunca recebe o token; fotos e leads passam
// pelos Route Handlers do próprio site.
import { cache } from 'react';

const BASE = (process.env.API_INTERNAL_URL ?? process.env.NEXT_PUBLIC_API_URL ?? 'http://localhost:5080').replace(/\/+$/, '');
const TIMEOUT_MS = 8_000;

export class ApiError extends Error {
  readonly status?: number;
  constructor(message: string, status?: number) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

/** Token do site (server-only) configurado por ambiente — nunca hardcoded no repositório. */
export function cabecalhoApiPublica(): Record<string, string> {
  const token = process.env.API_TOKEN?.trim();
  if (!token) {
    throw new ApiError(
      'API_TOKEN não configurado. Copie .env.example para .env e defina o token da API pública.',
      503
    );
  }
  return { 'X-Api-Token': token };
}

export function urlApiPublica(
  caminho: string,
  parametros: Record<string, string | number | undefined> = {}
): string {
  const url = new URL(`${BASE}/api/publica/v1${caminho.startsWith('/') ? caminho : `/${caminho}`}`);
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
  parametros: Record<string, string | number | undefined> = {}
): Promise<Response> {
  const url = urlApiPublica(caminho, parametros);
  const headers = cabecalhoApiPublica();
  try {
    return await fetch(url, {
      headers,
      signal: AbortSignal.timeout(TIMEOUT_MS),
      next: { revalidate: 60 },
    });
  } catch (erro) {
    console.error(`[site] API pública ${caminho}: falha ao chamar a API`, erro);
    throw new ApiError('API pública indisponível.', 503);
  }
}

async function lerJson<T>(resposta: Response, contexto: string): Promise<T> {
  try {
    return (await resposta.json()) as T;
  } catch (erro) {
    console.error(`[site] ${contexto}: resposta não é JSON`, erro);
    throw new ApiError('Resposta inválida da API pública.', resposta.status);
  }
}

export async function listarImoveis(filtros: Filtros = {}): Promise<Paged<ImovelResumo>> {
  // Sem token configurado (ex.: build de CI) o catálogo degrada para vazio; falhas
  // reais da API (5xx/rede) NÃO são mascaradas como catálogo vazio.
  if (!process.env.API_TOKEN?.trim()) {
    console.warn('[site] API_TOKEN ausente: catálogo vazio (páginas degradam sem consultar a API).');
    return VAZIO;
  }
  const resposta = await chamarApi('/imoveis', limpar(filtros));
  if (!resposta.ok) {
    const corpo = await resposta.text().catch(() => '');
    console.error(`[site] listarImoveis: API respondeu ${resposta.status}: ${corpo.slice(0, 300)}`);
    throw new ApiError('Não foi possível carregar os imóveis.', resposta.status);
  }
  return lerJson<Paged<ImovelResumo>>(resposta, 'listarImoveis');
}

/** Só 404 vira null; erro de rede, timeout, 401, 429 e 5xx lançam (error.tsx). */
export const obterImovel = cache(async (id: number): Promise<ImovelDetalhe | null> => {
  if (!Number.isSafeInteger(id) || id <= 0 || id > 2_147_483_647) return null;
  const resposta = await chamarApi(`/imoveis/${id}`);
  if (resposta.status === 404) return null;
  if (!resposta.ok) {
    const corpo = await resposta.text().catch(() => '');
    console.error(`[site] obterImovel(${id}): API respondeu ${resposta.status}: ${corpo.slice(0, 300)}`);
    throw new ApiError('Não foi possível carregar o imóvel.', resposta.status);
  }
  return lerJson<ImovelDetalhe>(resposta, `obterImovel(${id})`);
});

/** URL pública da foto servida pelo proxy same-origin do site (o token fica no servidor). */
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
