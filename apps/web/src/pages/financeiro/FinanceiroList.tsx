import { useState } from 'react';
import {
  Alert,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  MenuItem,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import DownloadIcon from '@mui/icons-material/Download';
import ContentCopyIcon from '@mui/icons-material/ContentCopy';
import { DatePicker } from '@mui/x-date-pickers/DatePicker';
import { useForm } from 'react-hook-form';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { Link } from 'react-router-dom';
import { MensalidadesApi, PessoasApi, PrestacaoApi, InformesApi, CobrancasApi } from '../../api/endpoints';
import type { CobrancaEmitida } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Mensalidade, MensalidadeStatus } from '../../api/types';
import { brl, competencia, dt, FORMA_PAGAMENTO, MENSALIDADE_STATUS, statusColor } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import PageCard from '../../ui/PageCard';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import { useToast } from '../../ui/Toast';
import Confirmar from '../../ui/Confirmar';
import { CampoData, CampoNumero, CampoSelect, CampoTexto } from '../../ui/fields';

export default function FinanceiroList() {
  const { hasRole } = useAuth();
  const toast = useToast();
  const qc = useQueryClient();
  const [filtros, setFiltros] = useState<{ status?: string; competencia?: string; vencimentoDe?: string; vencimentoAte?: string; search?: string }>({});
  const [pagina, setPagina] = useState(1);
  const [baixando, setBaixando] = useState<Mensalidade | null>(null);
  const [prestacaoCompetencia, setPrestacaoCompetencia] = useState<dayjs.Dayjs | null>(dayjs().subtract(1, 'month').startOf('month'));
  const [prestacaoProprietario, setPrestacaoProprietario] = useState<number | undefined>();
  const [informeAno, setInformeAno] = useState<dayjs.Dayjs | null>(dayjs().startOf('year'));
  const [informeProprietario, setInformeProprietario] = useState<number | undefined>();
  const [cobrancaResult, setCobrancaResult] = useState<CobrancaEmitida | null>(null);

  const { data: proprietarios } = useQuery({
    queryKey: ['pessoas', 'proprietarios-financeiro'],
    queryFn: () => PessoasApi.listar({ papel: 'proprietario', tamanho: 100 }),
  });

  const { data, isLoading } = useQuery({
    queryKey: ['mensalidades', filtros, pagina],
    queryFn: () =>
      MensalidadesApi.listar({
        status: filtros.status === 'todos' ? undefined : filtros.status,
        competencia: filtros.competencia,
        vencimentoDe: filtros.vencimentoDe,
        vencimentoAte: filtros.vencimentoAte,
        search: filtros.search || undefined,
        pagina,
        tamanho: 20,
      }),
    placeholderData: keepPreviousData,
  });

  const estornar = useMutation({
    mutationFn: (id: number) => MensalidadesApi.estornar(id),
    onSuccess: () => {
      toast.success('Baixa estornada.');
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const recibo = useMutation({
    mutationFn: (m: Mensalidade) => MensalidadesApi.recibo(m),
    onError: (e) => toast.error(apiError(e).title),
  });

  const gerarPrestacao = useMutation({
    mutationFn: () => {
      const comp = prestacaoCompetencia ?? dayjs().startOf('month');
      const proprietario = proprietarios?.items.find((p) => p.id === prestacaoProprietario);
      return PrestacaoApi.gerar(comp.format('YYYY-MM-DD'), prestacaoProprietario!, proprietario?.nome ?? '');
    },
    onSuccess: () => toast.success('Prestação de contas gerada.'),
    onError: (e) => toast.error(apiError(e).title),
  });

  const gerarInforme = useMutation({
    mutationFn: () => {
      const ano = informeAno?.year() ?? dayjs().year();
      const proprietario = proprietarios?.items.find((p) => p.id === informeProprietario);
      return InformesApi.gerar(informeProprietario!, ano, proprietario?.nome ?? '');
    },
    onSuccess: () => toast.success('Informe de rendimentos gerado.'),
    onError: (e) => toast.error(apiError(e).title),
  });

  const emitirCobranca = useMutation({
    mutationFn: (v: { mensalidadeId: number; via: 'boleto' | 'pix' }) => CobrancasApi.emitir(v.mensalidadeId, v.via),
    onSuccess: (cobranca) => {
      setCobrancaResult(cobranca);
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const podeBaixar = hasRole('Admin', 'Financeiro');
  const podePrestacao = hasRole('Admin', 'Financeiro');

  return (
    <Stack spacing={2}>
      {podePrestacao && (
        <PageCard titulo="Prestação de contas e informes ao proprietário">
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} flexWrap="wrap" useFlexGap>
            <DatePicker
              label="Competência"
              views={['year', 'month']}
              openTo="month"
              format="MM/YYYY"
              value={prestacaoCompetencia}
              onChange={setPrestacaoCompetencia}
              maxDate={dayjs().endOf('month')}
              slotProps={{ textField: { size: 'small', sx: { width: { xs: '100%', sm: 150 } } } }}
            />
            <TextField
              select label="Proprietário" value={prestacaoProprietario ?? ''}
              onChange={(e) => {
                const v = e.target.value ? Number(e.target.value) : undefined;
                setPrestacaoProprietario(v);
                setInformeProprietario(v);
              }}
              sx={{ width: { xs: '100%', sm: 260 } }}
            >
              <MenuItem value="">—</MenuItem>
              {(proprietarios?.items ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.nome}</MenuItem>)}
            </TextField>
            <Button
              variant="contained"
              disabled={!prestacaoProprietario || !prestacaoCompetencia || gerarPrestacao.isPending}
              onClick={() => gerarPrestacao.mutate()}
            >
              Prestação mensal (PDF)
            </Button>
            <DatePicker
              label="Ano-calendário"
              views={['year']}
              openTo="year"
              format="YYYY"
              value={informeAno}
              onChange={setInformeAno}
              maxDate={dayjs().endOf('year')}
              slotProps={{ textField: { size: 'small', sx: { width: { xs: '100%', sm: 150 } } } }}
            />
            <Button
              variant="outlined"
              disabled={!informeProprietario || !informeAno || gerarInforme.isPending}
              onClick={() => gerarInforme.mutate()}
            >
              Informe de rendimentos do ano (PDF)
            </Button>
          </Stack>
          <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 1.5 }}>
            Prestação: receitas, taxa de adm. e repasse líquido · Informe: ano-calendário para o IR do locador.
          </Typography>
        </PageCard>
      )}

      <PageCard
        titulo="Financeiro — mensalidades"
        extra={<Typography variant="caption" color="text.secondary">Repasse líquido = aluguel − taxa de administração</Typography>}
      >
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ mb: 2 }} flexWrap="wrap" useFlexGap>
          <TextField
            select label="Status" value={filtros.status ?? ''}
            onChange={(e) => { setPagina(1); setFiltros((f) => ({ ...f, status: e.target.value || undefined })); }}
            sx={{ width: { xs: '100%', sm: 160 } }}
          >
            <MenuItem value="">Todos</MenuItem>
            {Object.entries(MENSALIDADE_STATUS).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
          </TextField>
          <DatePicker
            label="Competência" views={['year', 'month']} openTo="month" format="MM/YYYY"
            onChange={(d) => {
              setPagina(1);
              setFiltros((f) => ({ ...f, competencia: d ? d.startOf('month').format('YYYY-MM-DD') : undefined }));
            }}
            slotProps={{ textField: { size: 'small', sx: { width: { xs: '100%', sm: 170 } } } }}
          />
          <DatePicker
            label="Vencimento a partir de" format="DD/MM/AAAA"
            onChange={(d) => {
              setPagina(1);
              setFiltros((f) => ({ ...f, vencimentoDe: d ? d.format('YYYY-MM-DD') : undefined }));
            }}
            slotProps={{ textField: { size: 'small', sx: { width: { xs: '100%', sm: 200 } } } }}
          />
          <TextField
            placeholder="Contrato, imóvel ou locatário"
            defaultValue={filtros.search ?? ''}
            onKeyDown={(e) => {
              if (e.key === 'Enter') { setPagina(1); setFiltros((f) => ({ ...f, search: (e.target as HTMLInputElement).value })); }
            }}
            sx={{ width: { xs: '100%', sm: 280 } }}
          />
        </Stack>

        <TabelaResponsiva
          rowKey="id"
          carregando={isLoading}
          dados={data?.items ?? []}
          camposVisiveis={5}
          paginacao={{
            current: pagina,
            pageSize: 20,
            total: data?.total ?? 0,
            onChange: setPagina,
            showTotal: (t) => `${t} mensalidade(s)`,
          }}
          tituloCartao={(m) => (
            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
              <Link to={`/contratos/${m.contratoId}`} onClick={(e) => e.stopPropagation()}>{m.contratoNumero}</Link>
              <Chip size="small" label={MENSALIDADE_STATUS[m.status]} color={statusColor(m.status)} />
              <strong>{brl(m.valorTotal)}</strong>
            </Stack>
          )}
          colunas={[
            { title: 'Contrato', dataIndex: 'contratoNumero', render: (n, r) => <Link to={`/contratos/${r.contratoId}`}>{n}</Link> },
            { title: 'Imóvel', dataIndex: 'imovelEndereco' },
            { title: 'Locatário', dataIndex: 'locatarioNome' },
            { title: 'Competência', dataIndex: 'competencia', render: competencia },
            { title: 'Vencimento', dataIndex: 'vencimento', render: dt },
            { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
            { title: 'Encargos', render: (_: unknown, r: Mensalidade) => brl(r.valorCondominio + r.valorIptu) },
            { title: 'Total', dataIndex: 'valorTotal', render: (v: number) => <strong>{brl(v)}</strong> },
            { title: 'Repasse líq.', dataIndex: 'valorRepasseLiquido', render: brl },
            { title: 'Status', dataIndex: 'status', render: (s: MensalidadeStatus) => <Chip size="small" label={MENSALIDADE_STATUS[s]} color={statusColor(s)} /> },
            { title: 'Atraso', dataIndex: 'diasAtraso', render: (d: number | null) => (d ? <Chip size="small" label={`${d}d`} color="error" /> : '—') },
            {
              title: 'Multa + juros', dataIndex: 'multaMora',
              render: (multa: number | null, m: Mensalidade) =>
                m.status === 'atrasado' && multa != null ? brl(multa + (m.jurosMora ?? 0)) : '—',
            },
            { title: 'Pago em', dataIndex: 'dataPagamento', render: dt },
            {
              title: 'Ações',
              render: (_: unknown, m: Mensalidade) => (
                <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
                  {podeBaixar && (m.status === 'pendente' || m.status === 'atrasado') && (
                    <>
                      <Button size="small" onClick={() => setBaixando(m)}>baixar</Button>
                      <Button size="small" onClick={() => emitirCobranca.mutate({ mensalidadeId: m.id, via: 'boleto' })}>boleto</Button>
                      <Button size="small" onClick={() => emitirCobranca.mutate({ mensalidadeId: m.id, via: 'pix' })}>PIX</Button>
                    </>
                  )}
                  {podeBaixar && m.status === 'pago' && (
                    <>
                      <Confirmar titulo="Estornar esta baixa?" onConfirm={() => estornar.mutate(m.id)}>
                        <Button size="small" color="error">estornar</Button>
                      </Confirmar>
                      <Button size="small" startIcon={<DownloadIcon />} onClick={() => recibo.mutate(m)}>recibo</Button>
                    </>
                  )}
                </Stack>
              ),
            },
          ]}
        />

        {baixando && (
          <BaixaModal
            mensalidade={baixando}
            onClose={() => setBaixando(null)}
            onSucesso={() => {
              setBaixando(null);
              qc.invalidateQueries({ queryKey: ['mensalidades'] });
              qc.invalidateQueries({ queryKey: ['dashboard'] });
            }}
          />
        )}

        <Dialog open={!!cobrancaResult} onClose={() => setCobrancaResult(null)} maxWidth="sm" fullWidth>
          <DialogTitle>
            Cobrança {cobrancaResult?.via.toUpperCase()} — {cobrancaResult ? brl(cobrancaResult.valor) : ''}
          </DialogTitle>
          <DialogContent>
            {cobrancaResult?.simulada ? (
              <Alert severity="warning" sx={{ mb: 2 }}>
                <strong>Cobrança SIMULADA — gateway inativo.</strong><br />
                {cobrancaResult.observacao ?? 'Configure Boletos:Ativo e o provedor para emissão real.'}
              </Alert>
            ) : (
              <Alert severity="success" sx={{ mb: 2 }}>Emitida via {cobrancaResult?.provedor}.</Alert>
            )}
            {cobrancaResult?.linhaDigitavel && (
              <Stack spacing={1} sx={{ mb: 2 }}>
                <Typography variant="caption" color="text.secondary">Linha digitável</Typography>
                <Stack direction="row" spacing={1} alignItems="center">
                  <TextField value={cobrancaResult.linhaDigitavel} slotProps={{ htmlInput: { readOnly: true } }} sx={{ fontFamily: 'monospace' }} />
                  <Button
                    aria-label="Copiar linha digitável"
                    onClick={() => navigator.clipboard?.writeText(cobrancaResult.linhaDigitavel ?? '')}
                  >
                    <ContentCopyIcon />
                  </Button>
                </Stack>
              </Stack>
            )}
            {cobrancaResult?.pixCopiaECola && (
              <Stack spacing={1} sx={{ mb: 2 }}>
                <Typography variant="caption" color="text.secondary">PIX copia e cola</Typography>
                <TextField
                  value={cobrancaResult.pixCopiaECola}
                  multiline
                  minRows={3}
                  slotProps={{ htmlInput: { readOnly: true } }}
                />
                <Button
                  startIcon={<ContentCopyIcon />}
                  onClick={() => navigator.clipboard?.writeText(cobrancaResult.pixCopiaECola ?? '')}
                  sx={{ alignSelf: 'flex-start' }}
                >
                  Copiar PIX
                </Button>
              </Stack>
            )}
            <Typography variant="caption" color="text.secondary">
              Vencimento {cobrancaResult ? dt(cobrancaResult.vencimento) : ''} · a cobrança acompanha a baixa/estorno automaticamente.
            </Typography>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setCobrancaResult(null)}>Fechar</Button>
          </DialogActions>
        </Dialog>
      </PageCard>
    </Stack>
  );
}

function BaixaModal({
  mensalidade, onClose, onSucesso,
}: {
  mensalidade: Mensalidade;
  onClose: () => void;
  onSucesso: () => void;
}) {
  const toast = useToast();
  const [salvando, setSalvando] = useState(false);
  const { control, handleSubmit } = useForm<{
    dataPagamento: dayjs.Dayjs;
    valorPago: number;
    formaPagamento: string;
    observacao: string;
  }>({
    defaultValues: {
      dataPagamento: dayjs(),
      valorPago: mensalidade.valorTotal,
      formaPagamento: 'pix',
      observacao: '',
    },
  });

  const confirmar = handleSubmit(async (v) => {
    setSalvando(true);
    try {
      await MensalidadesApi.baixar(mensalidade.id, {
        dataPagamento: v.dataPagamento.format('YYYY-MM-DD'),
        valorPago: v.valorPago ?? undefined,
        formaPagamento: v.formaPagamento,
        observacao: v.observacao || undefined,
      });
      toast.success(`Mensalidade de ${competencia(mensalidade.competencia)} baixada.`);
      onSucesso();
    } catch (e) {
      toast.error(apiError(e).title);
    } finally {
      setSalvando(false);
    }
  });

  return (
    <Dialog open onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>
        Baixa — {mensalidade.contratoNumero} · {competencia(mensalidade.competencia)} · {brl(mensalidade.valorTotal)}
      </DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <CampoData control={control} name="dataPagamento" label="Data do pagamento" maxDate={dayjs()} />
          <CampoNumero control={control} name="valorPago" label="Valor pago" prefix="R$" min={0.01} />
          <CampoSelect
            control={control} name="formaPagamento" label="Forma"
            options={Object.entries(FORMA_PAGAMENTO).map(([v, l]) => ({ value: v, label: l }))}
          />
          <CampoTexto control={control} name="observacao" label="Observação (opcional)" multiline rows={2} />
          <Typography variant="caption" color="text.secondary">
            O recibo em PDF fica disponível logo após registrar o pagamento.
          </Typography>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Cancelar</Button>
        <Button variant="contained" onClick={confirmar} disabled={salvando}>
          {salvando ? 'Registrando…' : 'Registrar pagamento'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
