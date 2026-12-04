import dayjs from 'dayjs';
import type {
  ContratoStatus, DocumentoStatus, DocumentoTipo, FormaPagamento, GarantiaTipo,
  IndiceReajuste, MensalidadeStatus, StatusImovel, TipoImovel,
} from '../api/types';

export const brl = (v: number | null | undefined) =>
  v == null ? '—' : v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

export const dt = (iso: string | null | undefined) => (iso ? dayjs(iso).format('DD/MM/YYYY') : '—');
export const dtHora = (iso: string | null | undefined) => (iso ? dayjs(iso).format('DD/MM/YYYY HH:mm') : '—');
export const competencia = (iso: string | null | undefined) => (iso ? dayjs(iso).format('MM/YYYY') : '—');

/** Converte flags de papéis ("proprietario, locatario") em rótulos. */
export const papeisLabel = (papeis: string): string =>
  papeis
    .split(',')
    .map((p) => PAPEL[p.trim() as keyof typeof PAPEL] ?? p)
    .filter(Boolean)
    .join(', ') || '—';

const PAPEL = {
  proprietario: 'Proprietário',
  locatario: 'Locatário',
  fiador: 'Fiador',
  corretor: 'Corretor',
};

export const TIPO_PESSOA = { fisica: 'Pessoa física', juridica: 'Pessoa jurídica' } as const;

export const TIPO_IMOVEL: Record<TipoImovel, string> = {
  apartamento: 'Apartamento',
  casa: 'Casa',
  salaComercial: 'Sala comercial',
  loja: 'Loja',
  galpao: 'Galpão',
  terreno: 'Terreno',
  rural: 'Rural',
};

export const STATUS_IMOVEL: Record<StatusImovel, string> = {
  disponivel: 'Disponível',
  locado: 'Locado',
  reservado: 'Reservado',
  inativo: 'Inativo',
};

export const DOC_TIPO: Record<DocumentoTipo, string> = {
  rg: 'RG',
  cnh: 'CNH',
  cpf: 'CPF',
  comprovanteResidencia: 'Comprovante de residência',
  comprovanteRenda: 'Comprovante de renda',
  holerite: 'Holerite',
  contratoTrabalho: 'Contrato de trabalho',
  iptu: 'IPTU',
  matriculaImovel: 'Matrícula do imóvel',
  outro: 'Outro',
};

export const DOC_STATUS: Record<DocumentoStatus, string> = {
  emAnalise: 'Em análise',
  aprovado: 'Aprovado',
  rejeitado: 'Rejeitado',
};

export const GARANTIA: Record<GarantiaTipo, string> = {
  nenhuma: 'Sem garantia',
  fiador: 'Fiador',
  caucao: 'Caução',
  seguroFianca: 'Seguro-fiança',
};

export const INDICE: Record<IndiceReajuste, string> = {
  igpm: 'IGP-M (FGV)',
  ipca: 'IPC-A (IBGE)',
  percentualFixo: 'Percentual fixo',
};

export const CONTRATO_STATUS: Record<ContratoStatus, string> = {
  ativo: 'Ativo',
  encerrado: 'Encerrado',
  rescindido: 'Rescindido',
};

export const MENSALIDADE_STATUS: Record<MensalidadeStatus, string> = {
  pendente: 'Pendente',
  pago: 'Pago',
  atrasado: 'Atrasado',
  cancelada: 'Cancelada',
};

export const FORMA_PAGAMENTO: Record<FormaPagamento, string> = {
  dinheiro: 'Dinheiro',
  pix: 'PIX',
  transferencia: 'Transferência',
  deposito: 'Depósito',
  boleto: 'Boleto',
};

export const ROLE_LABEL: Record<string, string> = {
  Admin: 'Administrador',
  Corretor: 'Corretor',
  Financeiro: 'Financeiro',
};

export const LEAD_ORIGEM: Record<string, string> = {
  site: 'Site',
  zap: 'Zap',
  vivaReal: 'VivaReal',
  olx: 'OLX',
  manual: 'Manual',
};

export const LEAD_STATUS: Record<string, string> = {
  novo: 'Novo',
  emAtendimento: 'Em atendimento',
  visitaAgendada: 'Visita agendada',
  convertido: 'Convertido',
  perdido: 'Perdido',
};

/** Cores aceitas pelo Chip do MUI (substituem os nomes do antd). */
export type ChipColor = 'default' | 'primary' | 'secondary' | 'error' | 'info' | 'success' | 'warning';

export const leadStatusColor = (status: string): ChipColor =>
  ({
    novo: 'warning',
    emAtendimento: 'info',
    visitaAgendada: 'info',
    convertido: 'success',
    perdido: 'default',
  } as Record<string, ChipColor>)[status] ?? 'default';

export const leadOrigemColor = (origem: string): ChipColor =>
  ({
    site: 'info',
    zap: 'primary',
    vivaReal: 'warning',
    olx: 'secondary',
    manual: 'default',
  } as Record<string, ChipColor>)[origem] ?? 'default';

/** Status de chip por situação de mensalidade. */
export const statusColor = (status: MensalidadeStatus): ChipColor =>
  ({ pendente: 'info', pago: 'success', atrasado: 'error', cancelada: 'default' } as Record<MensalidadeStatus, ChipColor>)[status];

export const docStatusColor = (status: DocumentoStatus): ChipColor =>
  ({ emAnalise: 'warning', aprovado: 'success', rejeitado: 'error' } as Record<DocumentoStatus, ChipColor>)[status];

export const contratoStatusColor = (status: ContratoStatus): ChipColor =>
  ({ ativo: 'success', encerrado: 'default', rescindido: 'error' } as Record<ContratoStatus, ChipColor>)[status];
