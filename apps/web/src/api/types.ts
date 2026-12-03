// Tipos espelhando os DTOs da API (apps/api/Dtos). Enums chegam como strings camelCase.

export interface UsuarioLogado {
  id: number;
  nome: string;
  email: string;
  role: 'Admin' | 'Corretor' | 'Financeiro';
}

export interface LoginResponse {
  token: string;
  usuario: UsuarioLogado;
}

export interface PagedResult<T> {
  items: T[];
  pagina: number;
  tamanhoPagina: number;
  total: number;
}

// ---------------------------------------------------------------- pessoas

export interface PessoaResumo {
  id: number;
  nome: string;
  tipoPessoa: 'fisica' | 'juridica';
  cpfCnpj: string | null;
  email: string | null;
  telefone: string | null;
  papeis: string;
  ativo: boolean;
}

export interface Pessoa {
  id: number;
  nome: string;
  tipoPessoa: 'fisica' | 'juridica';
  cpfCnpj: string | null;
  rg: string | null;
  orgaoEmissor: string | null;
  nacionalidade: string | null;
  estadoCivil: string | null;
  profissao: string | null;
  email: string | null;
  telefone: string | null;
  enderecoLogradouro: string | null;
  enderecoNumero: string | null;
  enderecoComplemento: string | null;
  enderecoBairro: string | null;
  enderecoCidade: string | null;
  enderecoUf: string | null;
  enderecoCep: string | null;
  papeis: string;
  ativo: boolean;
  observacoes: string | null;
  criadoEm: string;
  totalDocumentos: number;
  pendencias: number;
}

export type Papel = 'proprietario' | 'locatario' | 'fiador' | 'corretor';

export interface PessoaInput {
  nome: string;
  tipoPessoa: 'fisica' | 'juridica';
  cpfCnpj?: string | null;
  rg?: string | null;
  orgaoEmissor?: string | null;
  nacionalidade?: string | null;
  estadoCivil?: string | null;
  profissao?: string | null;
  email?: string | null;
  telefone?: string | null;
  enderecoLogradouro?: string | null;
  enderecoNumero?: string | null;
  enderecoComplemento?: string | null;
  enderecoBairro?: string | null;
  enderecoCidade?: string | null;
  enderecoUf?: string | null;
  enderecoCep?: string | null;
  papeis: string;
  observacoes?: string | null;
}

// ---------------------------------------------------------------- documentos

export type DocumentoTipo =
  | 'rg' | 'cnh' | 'cpf' | 'comprovanteResidencia' | 'comprovanteRenda'
  | 'holerite' | 'contratoTrabalho' | 'iptu' | 'matriculaImovel' | 'outro';

export type DocumentoStatus = 'emAnalise' | 'aprovado' | 'rejeitado';

export interface Documento {
  id: number;
  pessoaId: number;
  tipo: DocumentoTipo;
  nomeArquivoOriginal: string;
  contentType: string;
  tamanhoBytes: number;
  status: DocumentoStatus;
  observacaoAnalise: string | null;
  validade: string | null;
  enviadoEm: string;
  analisadoEm: string | null;
  analisadoPorNome: string | null;
}

export interface ChecklistItem {
  tipo: DocumentoTipo;
  exigido: boolean;
  status: DocumentoStatus | null;
  documentoId: number | null;
  validade: string | null;
  pendente: boolean;
}

export interface Checklist {
  pessoaId: number;
  nome: string;
  papeis: string;
  itens: ChecklistItem[];
}

// ---------------------------------------------------------------- imóveis

export type TipoImovel = 'apartamento' | 'casa' | 'salaComercial' | 'loja' | 'galpao' | 'terreno' | 'rural';
export type StatusImovel = 'disponivel' | 'locado' | 'reservado' | 'inativo';
export type FinalidadeImovel = 'locacao' | 'venda' | 'ambas';

export interface Foto {
  id: number;
  nomeArquivo: string;
  ordem: number;
  capa: boolean;
}
export interface ImovelResumo {
  id: number;
  codigo: string;
  tipoImovel: TipoImovel;
  status: StatusImovel;
  finalidade: FinalidadeImovel;
  endereco: string;
  bairro: string;
  cidade: string;
  quartos: number;
  vagas: number;
  valorAluguel: number;
  valorVenda: number | null;
  valorCondominio: number;
  valorIptu: number;
  fotoCapaId: number | null;
}

export interface Imovel {
  id: number;
  codigo: string;
  tipoImovel: TipoImovel;
  status: StatusImovel;
  finalidade: FinalidadeImovel;
  proprietario: PessoaResumo;
  logradouro: string;
  numero: string;
  complemento: string | null;
  bairro: string;
  cidade: string;
  uf: string;
  cep: string;
  condominioNome: string | null;
  quartos: number;
  banheiros: number;
  vagas: number;
  areaUtil: number | null;
  areaTotal: number | null;
  valorAluguel: number;
  valorVenda: number | null;
  valorCondominio: number;
  valorIptu: number;
  taxaAdministracaoPercentual: number;
  descricao: string | null;
  observacoesInternas: string | null;
  anuncioTitulo: string | null;
  anuncioDescricao: string | null;
  publicarZapVivaReal: boolean;
  publicarOlx: boolean;
  publicarSite: boolean;
  fotos: Foto[];
  criadoEm: string;
}

export interface ImovelInput {
  tipoImovel: TipoImovel;
  proprietarioId: number;
  logradouro: string;
  numero: string;
  complemento?: string | null;
  bairro: string;
  cidade: string;
  uf: string;
  cep: string;
  condominioNome?: string | null;
  quartos: number;
  banheiros: number;
  vagas: number;
  areaUtil?: number | null;
  areaTotal?: number | null;
  finalidade: FinalidadeImovel;
  valorAluguel: number;
  valorVenda?: number | null;
  valorCondominio: number;
  valorIptu: number;
  taxaAdministracaoPercentual: number;
  descricao?: string | null;
  observacoesInternas?: string | null;
  anuncioTitulo?: string | null;
  anuncioDescricao?: string | null;
  publicarZapVivaReal: boolean;
  publicarOlx: boolean;
  publicarSite: boolean;
}

// ---------------------------------------------------------------- contratos

export type GarantiaTipo = 'nenhuma' | 'fiador' | 'caucao' | 'seguroFianca';
export type IndiceReajuste = 'igpm' | 'ipca' | 'percentualFixo';
export type ContratoStatus = 'ativo' | 'encerrado' | 'rescindido';
export type PartePapel = 'locatario' | 'fiador';

export interface ContratoResumo {
  id: number;
  numero: string;
  status: ContratoStatus;
  imovelCodigo: string;
  imovelEndereco: string;
  locatarioNome: string;
  dataInicio: string;
  dataFim: string;
  valorAluguel: number;
  valorTotal: number;
  mensalidadesPendentes: number;
}

export interface Parte {
  pessoaId: number;
  papel: PartePapel;
  nome: string;
  cpfCnpj: string | null;
}

export interface Reajuste {
  id: number;
  competencia: string;
  indice: IndiceReajuste;
  percentual: number;
  valorAnterior: number;
  valorNovo: number;
  aplicadoEm: string;
}

export interface Contrato {
  id: number;
  numero: string;
  status: ContratoStatus;
  imovelId: number;
  imovelCodigo: string;
  imovelEndereco: string;
  imovelBairro: string;
  imovelCidade: string;
  imovelCondominio: string | null;
  proprietarioNome: string;
  dataInicio: string;
  dataFim: string;
  prazoMeses: number;
  diaVencimento: number;
  valorAluguel: number;
  valorCondominio: number;
  valorIptu: number;
  valorTotalMensal: number;
  taxaAdministracaoPercentual: number;
  garantia: GarantiaTipo;
  valorCaucao: number | null;
  seguroFiancaNome: string | null;
  indiceReajuste: IndiceReajuste;
  percentualReajusteFixo: number | null;
  multaRescisoriaAluguais: number;
  clausulasTexto: string;
  observacoes: string | null;
  partes: Parte[];
  reajustes: Reajuste[];
  criadoEm: string;
  encerradoEm: string | null;
  dataEncerramentoEfetiva: string | null;
  multaCobrada: number | null;
  motivoEncerramento: string | null;
}

export interface ContratoInput {
  imovelId: number;
  dataInicio: string;
  dataFim: string;
  diaVencimento: number;
  valorAluguel: number;
  valorCondominio: number | null;
  valorIptu: number | null;
  taxaAdministracaoPercentual: number;
  garantia: GarantiaTipo;
  valorCaucao: number | null;
  seguroFiancaNome: string | null;
  indiceReajuste: IndiceReajuste;
  percentualReajusteFixo: number | null;
  multaRescisoriaAluguais: number;
  partes: { pessoaId: number; papel: PartePapel }[];
  clausulaIds: number[];
  clausulasExtras: string | null;
  observacoes: string | null;
}

export interface PendenciaDocumental {
  pessoaId: number;
  pessoaNome: string;
  papel: PartePapel | number;
  tiposPendentes: (DocumentoTipo | number)[];
}

// ---------------------------------------------------------------- financeiro

export type MensalidadeStatus = 'pendente' | 'pago' | 'atrasado' | 'cancelada';
export type FormaPagamento = 'dinheiro' | 'pix' | 'transferencia' | 'deposito' | 'boleto';

export interface Mensalidade {
  id: number;
  contratoId: number;
  contratoNumero: string;
  imovelId: number;
  imovelEndereco: string;
  locatarioNome: string;
  proprietarioNome: string;
  competencia: string;
  vencimento: string;
  valorAluguel: number;
  valorCondominio: number;
  valorIptu: number;
  valorTotal: number;
  sequencia: number;
  status: MensalidadeStatus;
  dataPagamento: string | null;
  valorPago: number | null;
  formaPagamento: FormaPagamento | null;
  observacao: string | null;
  valorRepasseLiquido: number;
  /// <summary>Encargos moratórios (B6) quando atrasada.</summary>
  diasAtraso: number | null;
  multaMora: number | null;
  jurosMora: number | null;
}

// ---------------------------------------------------------------- leads

export type LeadOrigem = 'site' | 'zap' | 'vivaReal' | 'olx' | 'manual';
export type LeadStatus = 'novo' | 'emAtendimento' | 'visitaAgendada' | 'convertido' | 'perdido';

export interface LeadResumo {
  id: number;
  nome: string;
  email: string | null;
  telefone: string | null;
  origem: LeadOrigem;
  imovelId: number | null;
  imovelCodigo: string | null;
  corretorResponsavelId: number | null;
  corretorNome: string | null;
  status: LeadStatus;
  criadoEm: string;
}

export interface LeadInteracao {
  id: number;
  usuarioNome: string;
  data: string;
  texto: string;
}

export interface Lead {
  id: number;
  nome: string;
  email: string | null;
  telefone: string | null;
  mensagem: string | null;
  origem: LeadOrigem;
  imovelId: number | null;
  imovelCodigo: string | null;
  imovelEndereco: string | null;
  corretorResponsavelId: number | null;
  corretorNome: string | null;
  status: LeadStatus;
  criadoEm: string;
  interacoes: LeadInteracao[];
}

export interface LeadManualInput {
  nome: string;
  email?: string | null;
  telefone?: string | null;
  mensagem?: string | null;
  imovelId?: number | null;
  origem: LeadOrigem;
}

// ---------------------------------------------------------------- vistorias (B5)

export type VistoriaTipo = 'entrada' | 'saida';
export type VistoriaStatus = 'agendada' | 'realizada';

export interface VistoriaItem {
  comodo: string;
  descricao: string;
}

export interface VistoriaFoto {
  id: number;
  nomeArquivo: string;
  ordem: number;
}

export interface Vistoria {
  id: number;
  contratoId: number;
  contratoNumero: string;
  imovelEndereco: string;
  locatarioNome: string;
  tipo: VistoriaTipo;
  status: VistoriaStatus;
  data: string;
  observacoesGerais: string | null;
  acompanhanteLocatario: string | null;
  criadoEm: string;
  realizadaEm: string | null;
  itens: VistoriaItem[];
  fotos: VistoriaFoto[];
}

export interface VistoriaInput {
  tipo: VistoriaTipo;
  data: string;
  observacoesGerais?: string | null;
  acompanhanteLocatario?: string | null;
  itens: VistoriaItem[];
}

// ---------------------------------------------------------------- dashboard

export interface Dashboard {
  imoveisDisponiveis: number;
  imoveisLocados: number;
  contratosAtivos: number;
  leadsNovos: number;
  receitaMensalPrevista: number;
  mensalidadesAVencer: number;
  valorAVencer: number;
  mensalidadesVencidas: number;
  valorVencido: number;
  arrecadadoMesAtual: number;
  proximasMensalidades: {
    mensalidadeId: number;
    contratoId: number;
    locatarioNome: string;
    imovelEndereco: string;
    vencimento: string;
    valorTotal: number;
    status: MensalidadeStatus;
  }[];
  contratosAExpirar: {
    contratoId: number;
    numero: string;
    imovelEndereco: string;
    locatarioNome: string;
    dataFim: string;
    diasRestantes: number;
    valorAluguel: number;
  }[];
  pendenciasDocumentais: {
    pessoaId: number;
    nome: string;
    papeis: string;
    tiposPendentes: (DocumentoTipo | number)[];
  }[];
  arrecadacaoUltimos6Meses: { competencia: string; valorArrecadado: number }[];
}

// ---------------------------------------------------------------- cláusulas / usuários

export interface Clausula {
  id: number;
  titulo: string;
  texto: string;
  ordem: number;
  ativa: boolean;
  versao: number;
  atualizadoEm: string;
}

export interface ClausulaInput {
  titulo: string;
  texto: string;
  ordem: number;
  ativa: boolean;
}

export interface Usuario {
  id: number;
  nome: string;
  email: string;
  role: 'Admin' | 'Corretor' | 'Financeiro';
  ativo: boolean;
  criadoEm: string;
}
