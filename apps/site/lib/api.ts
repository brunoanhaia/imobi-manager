// Cliente da API pública v1 (RF-APIPUB-01) — o site nunca acessa o banco interno (D6).

const BASE = process.env.NEXT_PUBLIC_API_URL ?? 'http://localhost:5080';
const TOKEN = process.env.NEXT_PUBLIC_API_TOKEN ?? '';

/** Token público configurado por ambiente — nunca hardcoded no repositório. */
function tokenRequisitado(): string {
  if (!TOKEN) {
    throw new Error(
      'NEXT_PUBLIC_API_TOKEN não configurado. Copie .env.example para .env e defina o token da API pública.'
    );
  }
  return TOKEN;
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
}

function limpar(filtros: Filtros): Record<string, string> {
  const query: Record<string, string> = { token: tokenRequisitado(), tamanho: '12' };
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

export async function listarImoveis(filtros: Filtros = {}): Promise<Paged<ImovelResumo>> {
  try {
    const query = new URLSearchParams(limpar(filtros));
    const res = await fetch(`${BASE}/api/publica/v1/imoveis?${query}`, {
      next: { revalidate: 60 },
    });
    if (!res.ok) return VAZIO;
    return (await res.json()) as Paged<ImovelResumo>;
  } catch {
    return VAZIO; // API fora do ar (ex.: build sem backend) → site degrada sem erro
  }
}

export async function obterImovel(id: number): Promise<ImovelDetalhe | null> {
  try {
    const res = await fetch(`${BASE}/api/publica/v1/imoveis/${id}?token=${encodeURIComponent(tokenRequisitado())}`, {
      next: { revalidate: 60 },
    });
    if (!res.ok) return null;
    return (await res.json()) as ImovelDetalhe;
  } catch {
    return null;
  }
}

export function fotoUrl(fotoId: number): string {
  return `${BASE}/api/publica/v1/fotos/${fotoId}?token=${encodeURIComponent(tokenRequisitado())}`;
}

export async function enviarLead(dados: {
  nome: string;
  email?: string;
  telefone?: string;
  mensagem?: string;
  imovelId?: number;
}): Promise<{ ok: boolean; erro?: string }> {
  try {
    const res = await fetch(`${BASE}/api/publica/v1/leads?token=${encodeURIComponent(tokenRequisitado())}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(dados),
    });
    if (res.ok) return { ok: true };
    const problema = (await res.json()) as { title?: string };
    return { ok: false, erro: problema.title ?? 'Não foi possível enviar agora. Tente de novo.' };
  } catch {
    return { ok: false, erro: 'Serviço indisponível. Tente novamente em instantes.' };
  }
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
  if (i.finalidade !== 'locacao' && i.valorVenda) {
    return { valor: brl(i.valorVenda), sufixo: '' };
  }
  if (i.valorAluguel) {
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
