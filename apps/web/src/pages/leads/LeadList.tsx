import { useState } from 'react';
import {
  Box,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  Drawer,
  MenuItem,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import SearchIcon from '@mui/icons-material/Search';
import InputAdornment from '@mui/material/InputAdornment';
import { useForm } from 'react-hook-form';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { LeadsApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Lead, LeadManualInput, LeadResumo, LeadStatus } from '../../api/types';
import { dtHora, LEAD_ORIGEM, LEAD_STATUS, leadOrigemColor, leadStatusColor } from '../../utils/format';
import PageCard from '../../ui/PageCard';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import { useToast } from '../../ui/Toast';
import { CampoSelect, CampoTexto } from '../../ui/fields';

export default function LeadList() {
  const toast = useToast();
  const qc = useQueryClient();
  const [filtros, setFiltros] = useState<{ status?: string; origem?: string; search?: string }>({});
  const [pagina, setPagina] = useState(1);
  const [detalhe, setDetalhe] = useState<Lead | null>(null);
  const [manualAberto, setManualAberto] = useState(false);
  const manualForm = useForm<LeadManualInput>({
    defaultValues: { nome: '', email: '', telefone: '', origem: 'manual', mensagem: '' },
  });

  const { data, isLoading } = useQuery({
    queryKey: ['leads', filtros, pagina],
    queryFn: () =>
      LeadsApi.listar({
        status: filtros.status === 'todos' ? undefined : filtros.status,
        origem: filtros.origem === 'todas' ? undefined : filtros.origem,
        search: filtros.search || undefined,
        pagina,
        tamanho: 20,
      }),
    placeholderData: keepPreviousData,
  });

  const { data: corretores } = useQuery({ queryKey: ['corretores'], queryFn: LeadsApi.corretores });

  const abrirDetalhe = async (id: number) => setDetalhe(await LeadsApi.obter(id));

  const atualizar = useMutation({
    mutationFn: (v: { id: number; status: LeadStatus; corretorResponsavelId: number | null }) =>
      LeadsApi.atualizar(v.id, v.status, v.corretorResponsavelId),
    onSuccess: async (lead) => {
      toast.success('Lead atualizado.');
      qc.invalidateQueries({ queryKey: ['leads'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDetalhe(await LeadsApi.obter(lead.id));
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const interagir = useMutation({
    mutationFn: (v: { id: number; texto: string }) => LeadsApi.interacao(v.id, v.texto),
    onSuccess: async (lead) => {
      toast.success('Interação registrada.');
      qc.invalidateQueries({ queryKey: ['leads'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDetalhe(await LeadsApi.obter(lead.id));
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const criarManual = useMutation({
    mutationFn: (values: LeadManualInput) => LeadsApi.criar(values),
    onSuccess: () => {
      toast.success('Lead registrado.');
      qc.invalidateQueries({ queryKey: ['leads'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setManualAberto(false);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  return (
    <PageCard
      titulo="Leads — pipeline de atendimento"
      extra={
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => { manualForm.reset(); setManualAberto(true); }}>
          Registrar lead
        </Button>
      }
    >
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ mb: 2 }} flexWrap="wrap">
        <TextField
          select label="Status" value={filtros.status ?? ''}
          onChange={(e) => { setPagina(1); setFiltros((f) => ({ ...f, status: e.target.value || undefined })); }}
          sx={{ width: { xs: '100%', sm: 180 } }}
        >
          <MenuItem value="">Todos</MenuItem>
          {Object.entries(LEAD_STATUS).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
        </TextField>
        <TextField
          select label="Origem" value={filtros.origem ?? ''}
          onChange={(e) => { setPagina(1); setFiltros((f) => ({ ...f, origem: e.target.value || undefined })); }}
          sx={{ width: { xs: '100%', sm: 160 } }}
        >
          <MenuItem value="">Todas</MenuItem>
          {Object.entries(LEAD_ORIGEM).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
        </TextField>
        <TextField
          placeholder="Nome, e-mail ou telefone"
          defaultValue={filtros.search ?? ''}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              setPagina(1);
              setFiltros((f) => ({ ...f, search: (e.target as HTMLInputElement).value }));
            }
          }}
          sx={{ width: { xs: '100%', sm: 280 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }}
        />
      </Stack>

      <TabelaResponsiva
        rowKey="id"
        carregando={isLoading}
        dados={data?.items ?? []}
        paginacao={{
          current: pagina,
          pageSize: 20,
          total: data?.total ?? 0,
          onChange: setPagina,
          showTotal: (t) => `${t} lead(s)`,
        }}
        onRowClick={(r) => abrirDetalhe(r.id)}
        tituloCartao={(r) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <span>{r.nome}</span>
            <Chip size="small" label={LEAD_STATUS[r.status]} color={leadStatusColor(r.status)} />
          </Stack>
        )}
        colunas={[
          { title: 'Nome', dataIndex: 'nome' },
          { title: 'Contato', render: (_: unknown, r: LeadResumo) => r.email ?? r.telefone ?? '—' },
          { title: 'Origem', dataIndex: 'origem', render: (o: string) => <Chip size="small" label={LEAD_ORIGEM[o]} color={leadOrigemColor(o)} /> },
          {
            title: 'Imóvel', dataIndex: 'imovelId',
            render: (_: unknown, r: LeadResumo) => (r.imovelId ? <Link to={`/imoveis/${r.imovelId}`} onClick={(e) => e.stopPropagation()}>{r.imovelCodigo}</Link> : '—'),
          },
          { title: 'Responsável', dataIndex: 'corretorNome' },
          { title: 'Status', dataIndex: 'status', render: (s: string) => <Chip size="small" label={LEAD_STATUS[s]} color={leadStatusColor(s)} /> },
          { title: 'Recebido', dataIndex: 'criadoEm', render: dtHora },
        ]}
      />

      <Drawer
        anchor="right"
        open={!!detalhe}
        onClose={() => setDetalhe(null)}
        slotProps={{ paper: { sx: { width: { xs: '100%', sm: 560 } } } }}
      >
        {detalhe && (
          <Box sx={{ p: { xs: 2, sm: 3 } }}>
            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
              <Typography variant="h6">{detalhe.nome}</Typography>
              <Chip size="small" label={LEAD_STATUS[detalhe.status]} color={leadStatusColor(detalhe.status)} />
            </Stack>
            <Divider sx={{ my: 2 }} />

            <Stack spacing={1.5}>
              <Box>
                <Typography variant="caption" color="text.secondary">Origem</Typography>
                <Box><Chip size="small" label={LEAD_ORIGEM[detalhe.origem]} color={leadOrigemColor(detalhe.origem)} /></Box>
              </Box>
              <Box>
                <Typography variant="caption" color="text.secondary">Recebido em</Typography>
                <Typography variant="body2">{dtHora(detalhe.criadoEm)}</Typography>
              </Box>
              <Box>
                <Typography variant="caption" color="text.secondary">Contato</Typography>
                <Typography variant="body2">{detalhe.email ?? '—'}<br />{detalhe.telefone ?? '—'}</Typography>
              </Box>
              <Box>
                <Typography variant="caption" color="text.secondary">Imóvel de interesse</Typography>
                <Typography variant="body2">
                  {detalhe.imovelId
                    ? <Link to={`/imoveis/${detalhe.imovelId}`}>{detalhe.imovelCodigo} — {detalhe.imovelEndereco}</Link>
                    : '—'}
                </Typography>
              </Box>

              {detalhe.mensagem && (
                <Box>
                  <Typography variant="caption" color="text.secondary">Mensagem do contato</Typography>
                  <Typography variant="body2">{detalhe.mensagem}</Typography>
                </Box>
              )}

              <Divider />
              <Typography variant="subtitle2">Atendimento</Typography>
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
                <TextField
                  select label="Status" value={detalhe.status}
                  onChange={(e) => atualizar.mutate({ id: detalhe.id, status: e.target.value as LeadStatus, corretorResponsavelId: detalhe.corretorResponsavelId })}
                  sx={{ width: { xs: '100%', sm: 190 } }}
                >
                  {Object.entries(LEAD_STATUS).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
                </TextField>
                <TextField
                  select label="Responsável" value={detalhe.corretorResponsavelId ?? ''}
                  onChange={(e) => atualizar.mutate({ id: detalhe.id, status: detalhe.status, corretorResponsavelId: e.target.value ? Number(e.target.value) : null })}
                  sx={{ width: { xs: '100%', sm: 220 } }}
                >
                  <MenuItem value="">—</MenuItem>
                  {(corretores ?? []).map((c) => <MenuItem key={c.id} value={c.id}>{c.nome}</MenuItem>)}
                </TextField>
              </Stack>

              <InteracaoInput onEnviar={(texto) => interagir.mutate({ id: detalhe.id, texto })} carregando={interagir.isPending} />

              <Divider />
              <Typography variant="subtitle2">Histórico</Typography>
              <Stack spacing={1.5} sx={{ borderLeft: '2px solid', borderColor: 'divider', pl: 2 }}>
                {detalhe.interacoes.map((i) => (
                  <Box key={i.id}>
                    <Typography variant="caption" color="text.secondary">
                      {i.usuarioNome} — {dtHora(i.data)}
                    </Typography>
                    <Typography variant="body2">{i.texto}</Typography>
                  </Box>
                ))}
              </Stack>
            </Stack>
          </Box>
        )}
      </Drawer>

      <Dialog open={manualAberto} onClose={() => setManualAberto(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Registrar lead manualmente</DialogTitle>
        <DialogContent>
          <Stack component="form" id="lead-manual" spacing={2} sx={{ mt: 1 }} onSubmit={manualForm.handleSubmit((v) => criarManual.mutate(v))}>
            <CampoTexto control={manualForm.control} name="nome" label="Nome" rules={{ required: 'Obrigatório' }} />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <CampoTexto control={manualForm.control} name="email" label="E-mail" type="email" />
              <CampoTexto control={manualForm.control} name="telefone" label="Telefone" type="tel" />
            </Stack>
            <CampoSelect
              control={manualForm.control} name="origem" label="Origem"
              options={Object.entries(LEAD_ORIGEM).map(([v, l]) => ({ value: v, label: l }))}
            />
            <CampoTexto control={manualForm.control} name="mensagem" label="Observações" multiline rows={2} />
          </Stack>
          <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 1 }}>
            Informe ao menos e-mail ou telefone; mudanças de status ficam registradas no histórico.
          </Typography>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setManualAberto(false)}>Cancelar</Button>
          <Button variant="contained" onClick={() => manualForm.handleSubmit((v) => criarManual.mutate(v))()}>
            Registrar
          </Button>
        </DialogActions>
      </Dialog>
    </PageCard>
  );
}

function InteracaoInput({ onEnviar, carregando }: { onEnviar: (texto: string) => void; carregando: boolean }) {
  const [texto, setTexto] = useState('');
  return (
    <Stack direction="row" spacing={1}>
      <TextField
        placeholder="Registrar interação (ex.: ligou, agendou visita…)"
        value={texto}
        onChange={(e) => setTexto(e.target.value)}
        onKeyDown={(e) => { if (e.key === 'Enter' && texto.trim()) { onEnviar(texto.trim()); setTexto(''); } }}
      />
      <Button
        variant="contained"
        disabled={!texto.trim() || carregando}
        onClick={() => { onEnviar(texto.trim()); setTexto(''); }}
      >
        Registrar
      </Button>
    </Stack>
  );
}
