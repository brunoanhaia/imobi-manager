import { api } from './client';
import type {
  Checklist, Clausula, ClausulaInput, Contrato, ContratoInput, ContratoResumo,
  Dashboard, Documento, DocumentoStatus, DocumentoTipo, Foto, Imovel, ImovelInput,
  ImovelResumo, Lead, LeadManualInput, LeadResumo, LoginResponse, Mensalidade,
  PagedResult, Pessoa, PessoaInput, PessoaResumo, Usuario, UsuarioLogado, Vistoria, VistoriaFoto,
  VistoriaInput,
} from './types';

// ---------------------------------------------------------------- download de PDFs

async function downloadBlob(path: string, filename: string) {
  const res = await api.get(path, { responseType: 'blob' });
  const url = URL.createObjectURL(res.data);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}

// ---------------------------------------------------------------- auth

export const AuthApi = {
  login: (email: string, senha: string) =>
    api.post<LoginResponse>('/auth/login', { email, senha }).then((r) => r.data),
  me: () => api.get<UsuarioLogado>('/auth/me', { timeout: 10_000 }).then((r) => r.data),
};

// ---------------------------------------------------------------- pessoas

export const PessoasApi = {
  listar: (params: Record<string, unknown>) =>
    api.get<PagedResult<PessoaResumo>>('/pessoas', { params }).then((r) => r.data),
  obter: (id: number) => api.get<Pessoa>(`/pessoas/${id}`).then((r) => r.data),
  criar: (data: PessoaInput) => api.post<Pessoa>('/pessoas', data).then((r) => r.data),
  atualizar: (id: number, data: PessoaInput) => api.put<Pessoa>(`/pessoas/${id}`, data).then((r) => r.data),
  desativar: (id: number) => api.delete(`/pessoas/${id}`).then((r) => r.data),
  checklist: (id: number) => api.get<Checklist>(`/pessoas/${id}/checklist`).then((r) => r.data),
  documentos: (id: number) => api.get<Documento[]>(`/pessoas/${id}/documentos`).then((r) => r.data),
};

export const DocumentosApi = {
  enviar: (pessoaId: number, tipo: DocumentoTipo, validade: string | null, arquivo: File) => {
    const form = new FormData();
    form.append('arquivo', arquivo);
    form.append('tipo', tipo);
    if (validade) form.append('validade', validade);
    return api.post<Documento>(`/documentos/pessoa/${pessoaId}`, form).then((r) => r.data);
  },
  analisar: (id: number, status: DocumentoStatus, observacao: string | null) =>
    api.put<Documento>(`/documentos/${id}/analisar`, { status, observacao }).then((r) => r.data),
  baixar: (id: number) => downloadBlob(`/documentos/${id}/download`, `documento-${id}`),
};

// ---------------------------------------------------------------- imóveis

export const ImoveisApi = {
  listar: (params: Record<string, unknown>) =>
    api.get<PagedResult<ImovelResumo>>('/imoveis', { params }).then((r) => r.data),
  obter: (id: number) => api.get<Imovel>(`/imoveis/${id}`).then((r) => r.data),
  criar: (data: ImovelInput) => api.post<Imovel>('/imoveis', data).then((r) => r.data),
  atualizar: (id: number, data: ImovelInput) => api.put<Imovel>(`/imoveis/${id}`, data).then((r) => r.data),
  adicionarFotos: (id: number, arquivos: File[]) => {
    const form = new FormData();
    arquivos.forEach((f) => form.append('arquivos', f));
    return api.post<Foto[]>(`/imoveis/${id}/fotos`, form).then((r) => r.data);
  },
  definirCapa: (id: number, fotoId: number) => api.put(`/imoveis/${id}/fotos/${fotoId}/capa`).then((r) => r.data),
  removerFoto: (id: number, fotoId: number) => api.delete(`/imoveis/${id}/fotos/${fotoId}`).then((r) => r.data),
  foto: (fotoId: number) => api.get(`/imoveis/fotos/${fotoId}/arquivo`, { responseType: 'blob' }).then((r) => r.data),
};

// ---------------------------------------------------------------- contratos

export const ContratosApi = {
  listar: (params: Record<string, unknown>) =>
    api.get<PagedResult<ContratoResumo>>('/contratos', { params }).then((r) => r.data),
  obter: (id: number) => api.get<Contrato>(`/contratos/${id}`).then((r) => r.data),
  criar: (data: ContratoInput) => api.post<Contrato>('/contratos', data).then((r) => r.data),
  encerrar: (id: number, dataEfetiva: string, motivo: string | null) =>
    api.post(`/contratos/${id}/encerrar`, { dataEfetiva, motivo }).then((r) => r.data),
  renovar: (id: number, novaDataFim: string, novoValorAluguel: number | null) =>
    api.post<Contrato>(`/contratos/${id}/renovar`, { novaDataFim, novoValorAluguel }).then((r) => r.data),
  reajustar: (id: number, competencia: string, percentual: number) =>
    api.post(`/contratos/${id}/reajustar`, { competencia, percentual }).then((r) => r.data),
  pdf: (id: number, numero: string) => downloadBlob(`/contratos/${id}/pdf`, `contrato-${numero}.pdf`),
};

// ---------------------------------------------------------------- financeiro

export const MensalidadesApi = {
  listar: (params: Record<string, unknown>) =>
    api.get<PagedResult<Mensalidade>>('/mensalidades', { params }).then((r) => r.data),
  obter: (id: number) => api.get<Mensalidade>(`/mensalidades/${id}`).then((r) => r.data),
  baixar: (id: number, data: { dataPagamento?: string; valorPago?: number; formaPagamento: string; observacao?: string }) =>
    api.post<Mensalidade>(`/mensalidades/${id}/baixar`, data).then((r) => r.data),
  estornar: (id: number) => api.post<Mensalidade>(`/mensalidades/${id}/estornar`).then((r) => r.data),
  recibo: (m: Mensalidade) =>
    downloadBlob(`/mensalidades/${m.id}/recibo`, `recibo-${m.contratoNumero}-${String(m.sequencia).padStart(2, '0')}.pdf`),
};

// ---------------------------------------------------------------- B1: informe de rendimentos

export const InformesApi = {
  gerar: async (proprietarioId: number, ano: number, nome: string) => {
    const res = await api.get('/informes', {
      params: { proprietarioId, ano },
      responseType: 'blob',
    });
    const url = URL.createObjectURL(res.data);
    const link = document.createElement('a');
    link.href = url;
    link.download = `informe-rendimentos-${nome.replace(/\s+/g, '-').toLowerCase()}-${ano}.pdf`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  },
};

// ---------------------------------------------------------------- B2: cobranças

export interface Cobranca {
  id: number;
  mensalidadeId: number;
  via: 'boleto' | 'pix';
  status: 'emitida' | 'paga' | 'cancelada';
  vencimento: string;
  valor: number;
  linhaDigitavel: string | null;
  pixCopiaECola: string | null;
  simulada: boolean;
  provedor: string;
  observacao: string | null;
  criadoEm: string;
}

export interface CobrancaEmitida {
  id: number;
  via: string;
  valor: number;
  vencimento: string;
  linhaDigitavel: string | null;
  pixCopiaECola: string | null;
  simulada: boolean;
  provedor: string;
  observacao: string | null;
}

export const CobrancasApi = {
  emitir: (mensalidadeId: number, via: 'boleto' | 'pix') =>
    api.post<CobrancaEmitida>(`/mensalidades/${mensalidadeId}/cobranca`, { via }).then((r) => r.data),
  listar: (mensalidadeId: number) =>
    api.get<Cobranca[]>(`/mensalidades/${mensalidadeId}/cobrancas`).then((r) => r.data),
};

// ---------------------------------------------------------------- B3: prestação de contas

export const PrestacaoApi = {
  gerar: async (competencia: string, proprietarioId: number, nome: string) => {
    const res = await api.get('/prestacao', {
      params: { competencia, proprietarioId },
      responseType: 'blob',
    });
    const url = URL.createObjectURL(res.data);
    const link = document.createElement('a');
    link.href = url;
    link.download = `prestacao-${nome.replace(/\s+/g, '-').toLowerCase()}-${competencia.slice(0, 7)}.pdf`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  },
};

// ---------------------------------------------------------------- dashboard / cláusulas / usuários

export const DashboardApi = {
  montar: () => api.get<Dashboard>('/dashboard').then((r) => r.data),
};

// ---------------------------------------------------------------- leads (Fase 2)

export const LeadsApi = {
  listar: (params: Record<string, unknown>) =>
    api.get<PagedResult<LeadResumo>>('/leads', { params }).then((r) => r.data),
  obter: (id: number) => api.get<Lead>(`/leads/${id}`).then((r) => r.data),
  criar: (data: LeadManualInput) => api.post<Lead>('/leads', data).then((r) => r.data),
  atualizar: (id: number, status: string, corretorResponsavelId: number | null) =>
    api.put<Lead>(`/leads/${id}`, { status, corretorResponsavelId }).then((r) => r.data),
  interacao: (id: number, texto: string) =>
    api.post<Lead>(`/leads/${id}/interacoes`, { texto }).then((r) => r.data),
  corretores: () =>
    api.get<{ id: number; nome: string }[]>('/leads/corretores').then((r) => r.data),
};

export const ClausulasApi = {
  listar: (somenteAtivas = false) =>
    api.get<Clausula[]>('/clausulas', { params: { somenteAtivas } }).then((r) => r.data),
  criar: (data: ClausulaInput) => api.post<Clausula>('/clausulas', data).then((r) => r.data),
  atualizar: (id: number, data: ClausulaInput) => api.put<Clausula>(`/clausulas/${id}`, data).then((r) => r.data),
};

export const UsuariosApi = {
  listar: () => api.get<Usuario[]>('/usuarios').then((r) => r.data),
  criar: (data: { nome: string; email: string; senha: string; role: string }) =>
    api.post<Usuario>('/usuarios', data).then((r) => r.data),
  atualizar: (id: number, data: { nome: string; role: string; ativo: boolean }) =>
    api.put<Usuario>(`/usuarios/${id}`, data).then((r) => r.data),
  trocarSenha: (id: number, novaSenha: string) => api.put(`/usuarios/${id}/senha`, { novaSenha }).then((r) => r.data),
};

// ---------------------------------------------------------------- B7: índices de reajuste

export interface IndiceDto {
  percentual: number;
  referencia: string;
  fonte: string;
}

export const IndicesApi = {
  ipca: () => api.get<IndiceDto>('/indices/ipca').then((r) => r.data),
};

// ---------------------------------------------------------------- B5: vistorias

export const VistoriasApi = {
  listar: (contratoId: number) =>
    api.get<Vistoria[]>(`/contratos/${contratoId}/vistorias`).then((r) => r.data),
  criar: (contratoId: number, data: VistoriaInput) =>
    api.post<Vistoria>(`/contratos/${contratoId}/vistorias`, data).then((r) => r.data),
  realizar: (id: number, data: { observacoesGerais?: string; acompanhanteLocatario?: string }) =>
    api.put<Vistoria>(`/vistorias/${id}/realizada`, data).then((r) => r.data),
  adicionarFotos: (id: number, arquivos: File[]) => {
    const form = new FormData();
    arquivos.forEach((f) => form.append('arquivos', f));
    return api.post<VistoriaFoto[]>(`/vistorias/${id}/fotos`, form).then((r) => r.data);
  },
  laudo: (v: Vistoria) =>
    downloadBlob(`/vistorias/${v.id}/pdf`, `laudo-vistoria-${v.tipo}-${v.contratoNumero}.pdf`),
};
