import { useState } from 'react';
import {
  Accordion,
  AccordionDetails,
  AccordionSummary,
  Box,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import DownloadIcon from '@mui/icons-material/DownloadOutlined';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import { useForm } from 'react-hook-form';
import dayjs from 'dayjs';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ContratosApi, IndicesApi, MensalidadesApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Contrato, MensalidadeStatus } from '../../api/types';
import {
  brl, competencia, CONTRATO_STATUS, contratoStatusColor, dt,
  GARANTIA, INDICE, MENSALIDADE_STATUS, statusColor,
} from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import VistoriasCard from './VistoriasCard';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import PageCard from '../../ui/PageCard';
import { useToast } from '../../ui/Toast';
import { CampoData, CampoNumero, CampoTexto } from '../../ui/fields';

function Campo({ rotulo, valor, span }: { rotulo: string; valor: React.ReactNode; span?: number }) {
  return (
    <Box sx={{ gridColumn: span ? { xs: 'span 1', md: `span ${span}` } : undefined }}>
      <Typography variant="caption" color="text.secondary">{rotulo}</Typography>
      <Typography component="div" variant="body2" sx={{ wordBreak: 'break-word' }}>{valor}</Typography>
    </Box>
  );
}

export default function ContratoDetail() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { hasRole } = useAuth();
  const toast = useToast();
  const qc = useQueryClient();
  const contratoId = Number(id);
  const [pagina, setPagina] = useState(1);
  const [resultado, setResultado] = useState<{ titulo: string; linhas: string[] } | null>(null);

  const { data: contrato } = useQuery<Contrato>({
    queryKey: ['contrato', contratoId],
    queryFn: () => ContratosApi.obter(contratoId),
  });

  const { data: mensalidades } = useQuery({
    queryKey: ['mensalidades', 'contrato', contratoId, pagina],
    queryFn: () => MensalidadesApi.listar({ contratoId, pagina, tamanho: 12 }),
    placeholderData: keepPreviousData,
  });

  const pdf = useMutation({
    mutationFn: () => ContratosApi.pdf(contratoId, contrato!.numero),
    onError: (e) => toast.error(apiError(e).title),
  });

  const invalidar = () => {
    qc.invalidateQueries({ queryKey: ['contrato', contratoId] });
    qc.invalidateQueries({ queryKey: ['mensalidades'] });
    qc.invalidateQueries({ queryKey: ['dashboard'] });
  };

  const encerrar = useMutation({
    mutationFn: (v: { dataEfetiva: string; motivo: string | null }) =>
      ContratosApi.encerrar(contratoId, v.dataEfetiva, v.motivo),
    onSuccess: (r: { status: string; multaCobrada: number; mensalidadesCanceladas: number }) => {
      setResultado({
        titulo: `Contrato ${CONTRATO_STATUS[r.status as keyof typeof CONTRATO_STATUS].toLowerCase()}`,
        linhas: [
          `Multa rescisória: ${brl(r.multaCobrada)}`,
          `Mensalidades futuras canceladas: ${r.mensalidadesCanceladas}`,
          'O imóvel voltou a Disponível.',
        ],
      });
      invalidar();
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const renovar = useMutation({
    mutationFn: (v: { novaDataFim: string; novoValorAluguel: number | null }) =>
      ContratosApi.renovar(contratoId, v.novaDataFim, v.novoValorAluguel),
    onSuccess: () => {
      toast.success('Contrato renovado.');
      invalidar();
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const reajustar = useMutation({
    mutationFn: (v: { competencia: string; percentual: number }) =>
      ContratosApi.reajustar(contratoId, v.competencia, v.percentual),
    onSuccess: (r: { valorAnterior: number; valorNovo: number; mensalidadesAtualizadas: number }) => {
      setResultado({
        titulo: 'Reajuste aplicado',
        linhas: [
          `Aluguel: ${brl(r.valorAnterior)} → ${brl(r.valorNovo)}`,
          `Mensalidades pendentes atualizadas: ${r.mensalidadesAtualizadas}`,
        ],
      });
      invalidar();
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  if (!contrato) return <PageCard><Typography>Carregando…</Typography></PageCard>;

  const podeGerir = hasRole('Admin', 'Corretor') && contrato.status === 'ativo';
  const secoes = contrato.clausulasTexto.split('\n\n').map((secao, i) => {
    const idx = secao.indexOf('\n');
    const titulo = idx < 0 ? secao : secao.slice(0, idx);
    const texto = idx < 0 ? '' : secao.slice(idx + 1).trim();
    return { key: String(i), titulo: titulo.replace(/^## /, ''), texto };
  });

  return (
    <Stack spacing={3}>
      <PageCard
        titulo={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <span>{contrato.numero}</span>
            <Chip size="small" label={CONTRATO_STATUS[contrato.status]} color={contratoStatusColor(contrato.status)} />
          </Stack>
        }
        extra={
          <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap justifyContent="flex-end">
            <Button variant="outlined" startIcon={<DownloadIcon />} onClick={() => pdf.mutate()} disabled={pdf.isPending}>
              PDF do contrato
            </Button>
            {podeGerir && (
              <>
                <EncerrarModal onConfirm={(v) => encerrar.mutate(v)} />
                <RenovarModal dataFimAtual={contrato.dataFim} onConfirm={(v) => renovar.mutate(v)} />
                <ReajustarModal dataFim={contrato.dataFim} onConfirm={(v) => reajustar.mutate(v)} />
              </>
            )}
            <Button onClick={() => navigate('/contratos')}>Voltar</Button>
          </Stack>
        }
      >
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
          <Campo
            rotulo="Imóvel"
            span={2}
            valor={<><Link to={`/imoveis/${contrato.imovelId}`}>{contrato.imovelCodigo}</Link> — {contrato.imovelEndereco}, {contrato.imovelBairro}, {contrato.imovelCidade}</>}
          />
          <Campo rotulo="Proprietário" valor={contrato.proprietarioNome} />
          <Campo rotulo="Vigência" valor={`${dt(contrato.dataInicio)} → ${dt(contrato.dataFim)} (${contrato.prazoMeses} ${contrato.prazoMeses === 1 ? 'mês' : 'meses'})`} />
          <Campo rotulo="Vencimento" valor={`dia ${contrato.diaVencimento}`} />
          <Campo rotulo="Multa rescisória" valor={`${contrato.multaRescisoriaAluguais} aluguel(is)`} />
          <Campo rotulo="Aluguel" valor={brl(contrato.valorAluguel)} />
          <Campo rotulo="Condomínio" valor={brl(contrato.valorCondominio)} />
          <Campo rotulo="IPTU" valor={brl(contrato.valorIptu)} />
          <Campo rotulo="Total mensal" valor={<strong>{brl(contrato.valorTotalMensal)}</strong>} />
          <Campo rotulo="Taxa adm." valor={`${contrato.taxaAdministracaoPercentual}%`} />
          <Campo
            rotulo="Repasse líquido ao proprietário"
            valor={brl(Math.round(contrato.valorAluguel * (1 - contrato.taxaAdministracaoPercentual / 100) * 100) / 100)}
          />
          <Campo
            rotulo="Garantia"
            valor={`${GARANTIA[contrato.garantia]}${contrato.garantia === 'caucao' ? ` — ${brl(contrato.valorCaucao ?? 0)}` : ''}${contrato.garantia === 'seguroFianca' ? ` — ${contrato.seguroFiancaNome}` : ''}`}
          />
          <Campo
            rotulo="Reajuste"
            valor={`${INDICE[contrato.indiceReajuste]}${contrato.indiceReajuste === 'percentualFixo' ? ` — ${contrato.percentualReajusteFixo}%` : ''}`}
          />
          <Campo
            rotulo="Partes"
            span={2}
            valor={(
              <Stack direction="row" spacing={0.5} flexWrap="wrap" useFlexGap>
                {contrato.partes.map((p) => (
                  <Chip
                    key={p.pessoaId}
                    size="small"
                    color={p.papel === 'locatario' ? 'info' : 'secondary'}
                    label={<Link to={`/pessoas/${p.pessoaId}`}>{p.nome} ({p.papel === 'locatario' ? 'locatário' : 'fiador'})</Link>}
                  />
                ))}
              </Stack>
            )}
          />
          {contrato.multaCobrada != null && <Campo rotulo="Multa cobrada" valor={brl(contrato.multaCobrada)} />}
          {contrato.motivoEncerramento && <Campo rotulo="Motivo do encerramento" valor={contrato.motivoEncerramento} span={2} />}
        </Box>
      </PageCard>

      <PageCard titulo="Mensalidades geradas">
        <TabelaResponsiva
          rowKey="id"
          dados={mensalidades?.items ?? []}
          paginacao={{ current: pagina, pageSize: 12, total: mensalidades?.total ?? 0, onChange: setPagina }}
          tituloCartao={(m) => (
            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
              <span>#{m.sequencia} — {competencia(m.competencia)}</span>
              <Chip size="small" label={MENSALIDADE_STATUS[m.status]} color={statusColor(m.status)} />
              <strong>{brl(m.valorTotal)}</strong>
            </Stack>
          )}
          colunas={[
            { title: 'Seq.', dataIndex: 'sequencia' },
            { title: 'Competência', dataIndex: 'competencia', render: competencia },
            { title: 'Vencimento', dataIndex: 'vencimento', render: dt },
            { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
            { title: 'Cond.', dataIndex: 'valorCondominio', render: brl },
            { title: 'IPTU', dataIndex: 'valorIptu', render: brl },
            { title: 'Total', dataIndex: 'valorTotal', render: brl },
            { title: 'Status', dataIndex: 'status', render: (s: MensalidadeStatus) => <Chip size="small" label={MENSALIDADE_STATUS[s]} color={statusColor(s)} /> },
            { title: 'Pago em', dataIndex: 'dataPagamento', render: dt },
          ]}
        />
      </PageCard>

      <PageCard titulo="Cláusulas do contrato (texto consolidado)">
        {secoes.map((s, i) => (
          <Accordion key={s.key} disableGutters defaultExpanded={i === 0} elevation={0} sx={{ '&:before': { display: 'none' }, borderBottom: '1px solid', borderColor: 'divider' }}>
            <AccordionSummary expandIcon={<ExpandMoreIcon />} sx={{ px: 0 }}>
              <Typography variant="subtitle2" fontWeight={700}>{s.titulo}</Typography>
            </AccordionSummary>
            <AccordionDetails sx={{ px: 0 }}>
              <Typography variant="body2" sx={{ whiteSpace: 'pre-line' }}>{s.texto}</Typography>
            </AccordionDetails>
          </Accordion>
        ))}
      </PageCard>

      <VistoriasCard contratoId={contrato.id} />

      {contrato.reajustes.length > 0 && (
        <PageCard titulo="Histórico de reajustes">
          <TabelaResponsiva
            rowKey="id"
            dados={contrato.reajustes}
            tituloCartao={(r) => (
              <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                <span>{competencia(r.competencia)}</span>
                <Chip size="small" label={`${r.percentual}%`} />
                <span>{brl(r.valorAnterior)} → <strong>{brl(r.valorNovo)}</strong></span>
              </Stack>
            )}
            colunas={[
              { title: 'A partir de', dataIndex: 'competencia', render: competencia },
              { title: 'Índice', dataIndex: 'indice', render: (i: keyof typeof INDICE) => INDICE[i] },
              { title: 'Percentual', dataIndex: 'percentual', render: (p: number) => `${p}%` },
              { title: 'De', dataIndex: 'valorAnterior', render: brl },
              { title: 'Para', dataIndex: 'valorNovo', render: brl },
              { title: 'Aplicado em', dataIndex: 'aplicadoEm', render: dt },
            ]}
          />
        </PageCard>
      )}

      <Dialog open={!!resultado} onClose={() => setResultado(null)} maxWidth="xs" fullWidth>
        <DialogTitle>{resultado?.titulo}</DialogTitle>
        <DialogContent>
          {resultado?.linhas.map((l) => <Typography key={l} variant="body2">{l}</Typography>)}
        </DialogContent>
        <DialogActions>
          <Button variant="contained" onClick={() => setResultado(null)}>Fechar</Button>
        </DialogActions>
      </Dialog>
    </Stack>
  );
}

function EncerrarModal({ onConfirm }: { onConfirm: (v: { dataEfetiva: string; motivo: string | null }) => void }) {
  const [aberto, setAberto] = useState(false);
  const { control, handleSubmit } = useForm<{ dataEfetiva: dayjs.Dayjs; motivo: string }>({
    defaultValues: { dataEfetiva: dayjs(), motivo: '' },
  });

  return (
    <>
      <Button color="error" onClick={() => setAberto(true)}>Encerrar / rescindir</Button>
      <Dialog open={aberto} onClose={() => setAberto(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Encerramento ou rescisão</DialogTitle>
        <DialogContent>
          <Stack component="form" spacing={2} sx={{ mt: 1 }} onSubmit={handleSubmit((v) => { onConfirm({ dataEfetiva: v.dataEfetiva.format('YYYY-MM-DD'), motivo: v.motivo || null }); setAberto(false); })}>
            <CampoData control={control} name="dataEfetiva" label="Data efetiva da desocupação" rules={{ required: 'Obrigatório' }} />
            <CampoTexto control={control} name="motivo" label="Motivo (opcional)" multiline rows={2} placeholder="Ex.: acordo entre as partes, mudança da locatária…" />
            <Typography variant="caption" color="text.secondary">
              Antes do fim da vigência → rescisão com multa (limitada aos aluguéis restantes). No fim natural → encerramento sem multa.
              Mensalidades futuras pendentes serão canceladas e o imóvel volta a Disponível.
            </Typography>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setAberto(false)}>Cancelar</Button>
          <Button color="error" variant="contained" onClick={handleSubmit((v) => { onConfirm({ dataEfetiva: v.dataEfetiva.format('YYYY-MM-DD'), motivo: v.motivo || null }); setAberto(false); })}>
            Confirmar
          </Button>
        </DialogActions>
      </Dialog>
    </>
  );
}

function RenovarModal({
  dataFimAtual, onConfirm,
}: {
  dataFimAtual: string;
  onConfirm: (v: { novaDataFim: string; novoValorAluguel: number | null }) => void;
}) {
  const [aberto, setAberto] = useState(false);
  const { control, handleSubmit } = useForm<{ novaDataFim: dayjs.Dayjs; novoValorAluguel: number | null }>({
    defaultValues: { novaDataFim: dayjs(dataFimAtual).add(12, 'month'), novoValorAluguel: null },
  });

  const confirmar = handleSubmit((v) => {
    onConfirm({ novaDataFim: v.novaDataFim.format('YYYY-MM-DD'), novoValorAluguel: v.novoValorAluguel ?? null });
    setAberto(false);
  });

  return (
    <>
      <Button onClick={() => setAberto(true)}>Renovar</Button>
      <Dialog open={aberto} onClose={() => setAberto(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Renovação</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <CampoData control={control} name="novaDataFim" label="Nova data final" rules={{ required: 'Obrigatório' }} />
            <CampoNumero control={control} name="novoValorAluguel" label="Novo aluguel (opcional — atualiza pendentes)" prefix="R$" min={0.01} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setAberto(false)}>Cancelar</Button>
          <Button variant="contained" onClick={confirmar}>Renovar</Button>
        </DialogActions>
      </Dialog>
    </>
  );
}

function ReajustarModal({ dataFim, onConfirm }: { dataFim: string; onConfirm: (v: { competencia: string; percentual: number }) => void }) {
  const toast = useToast();
  const [aberto, setAberto] = useState(false);
  const [sugerindo, setSugerindo] = useState(false);
  const [fonteIndice, setFonteIndice] = useState<string | null>(null);
  const limite = dayjs(dataFim);
  const { control, handleSubmit, setValue } = useForm<{ competencia: dayjs.Dayjs; percentual: number }>({
    defaultValues: { competencia: dayjs().startOf('month'), percentual: 0 },
  });

  const sugerirIpca = async () => {
    setSugerindo(true);
    try {
      const indice = await IndicesApi.ipca();
      setValue('percentual', indice.percentual);
      setFonteIndice(`${indice.referencia} — ${indice.fonte}`);
    } catch (e) {
      toast.warning(apiError(e).title);
    } finally {
      setSugerindo(false);
    }
  };

  const confirmar = handleSubmit((v) => {
    onConfirm({ competencia: v.competencia.format('YYYY-MM-DD'), percentual: v.percentual });
    setAberto(false);
  });

  return (
    <>
      <Button onClick={() => setAberto(true)}>Reajustar</Button>
      <Dialog open={aberto} onClose={() => setAberto(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Reajuste de aluguel</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <CampoData control={control} name="competencia" label="Competência a partir da qual vale o novo valor" maxDate={limite} rules={{ required: 'Obrigatório' }} />
            <CampoNumero control={control} name="percentual" label="Percentual (%)" suffix="%" min={0.01} max={50} helperText={fonteIndice ?? undefined} rules={{ required: 'Obrigatório' }} />
            <Button variant="text" onClick={sugerirIpca} disabled={sugerindo} sx={{ alignSelf: 'flex-start' }}>
              Sugerir IPCA acumulado de 12 meses (IBGE)
            </Button>
            <Typography variant="caption" color="text.secondary">
              Atualiza o aluguel do contrato e todas as mensalidades pendentes a partir da competência escolhida.
            </Typography>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setAberto(false)}>Cancelar</Button>
          <Button variant="contained" onClick={confirmar}>Aplicar</Button>
        </DialogActions>
      </Dialog>
    </>
  );
}
