import { useState } from 'react';
import {
  Box,
  Button,
  Chip,
  Divider,
  Drawer,
  MenuItem,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import SearchIcon from '@mui/icons-material/Search';
import InputAdornment from '@mui/material/InputAdornment';
import { useForm, useWatch } from 'react-hook-form';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { ImoveisApi, PessoasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { FinalidadeImovel, ImovelInput, ImovelResumo, StatusImovel, TipoImovel } from '../../api/types';
import { brl, STATUS_IMOVEL, TIPO_IMOVEL } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import PageCard from '../../ui/PageCard';
import { useToast } from '../../ui/Toast';
import { CampoCheckbox, CampoNumero, CampoSelect, CampoTexto } from '../../ui/fields';

const statusColor: Record<StatusImovel, 'success' | 'info' | 'warning' | 'default'> = {
  disponivel: 'success', locado: 'info', reservado: 'warning', inativo: 'default',
};

const vazio: ImovelInput = {
  tipoImovel: 'apartamento',
  proprietarioId: 0,
  logradouro: '',
  numero: '',
  complemento: '',
  bairro: '',
  cidade: '',
  uf: '',
  cep: '',
  condominioNome: '',
  quartos: 0,
  banheiros: 1,
  vagas: 0,
  areaUtil: null,
  areaTotal: null,
  finalidade: 'locacao',
  valorAluguel: 0,
  valorVenda: null,
  valorCondominio: 0,
  valorIptu: 0,
  taxaAdministracaoPercentual: 10,
  descricao: '',
  observacoesInternas: '',
  anuncioTitulo: '',
  anuncioDescricao: '',
  publicarZapVivaReal: false,
  publicarOlx: false,
  publicarSite: false,
};

export default function ImovelList() {
  const { hasRole } = useAuth();
  const toast = useToast();
  const qc = useQueryClient();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [tipo, setTipo] = useState<string | undefined>();
  const [status, setStatus] = useState<string | undefined>();
  const [pagina, setPagina] = useState(1);
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<ImovelResumo | null>(null);
  const { control, handleSubmit, reset } = useForm<ImovelInput>({ defaultValues: vazio });
  const finalidade = useWatch({ control, name: 'finalidade' });

  const { data, isLoading } = useQuery({
    queryKey: ['imoveis', { search, tipo, status, pagina }],
    queryFn: () =>
      ImoveisApi.listar({
        search: search || undefined,
        tipo: tipo === 'todos' ? undefined : tipo,
        status: status === 'todos' ? undefined : status,
        pagina,
        tamanho: 20,
      }),
    placeholderData: keepPreviousData,
  });

  const { data: proprietarios } = useQuery({
    queryKey: ['pessoas', 'proprietarios'],
    queryFn: () => PessoasApi.listar({ papel: 'proprietario', tamanho: 100 }),
  });

  const salvar = useMutation({
    mutationFn: (values: ImovelInput) =>
      editando ? ImoveisApi.atualizar(editando.id, values) : ImoveisApi.criar(values),
    onSuccess: () => {
      toast.success('Imóvel salvo com sucesso.');
      qc.invalidateQueries({ queryKey: ['imoveis'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDrawerAberto(false);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const abrirForm = async (imovel: ImovelResumo | null) => {
    setEditando(imovel);
    if (imovel) {
      const detalhe = await ImoveisApi.obter(imovel.id);
      reset({
        tipoImovel: detalhe.tipoImovel,
        proprietarioId: detalhe.proprietario.id,
        logradouro: detalhe.logradouro,
        numero: detalhe.numero,
        complemento: detalhe.complemento ?? '',
        bairro: detalhe.bairro,
        cidade: detalhe.cidade,
        uf: detalhe.uf,
        cep: detalhe.cep,
        condominioNome: detalhe.condominioNome ?? '',
        quartos: detalhe.quartos,
        banheiros: detalhe.banheiros,
        vagas: detalhe.vagas,
        areaUtil: detalhe.areaUtil,
        areaTotal: detalhe.areaTotal,
        finalidade: detalhe.finalidade,
        valorAluguel: detalhe.valorAluguel,
        valorVenda: detalhe.valorVenda,
        valorCondominio: detalhe.valorCondominio,
        valorIptu: detalhe.valorIptu,
        taxaAdministracaoPercentual: detalhe.taxaAdministracaoPercentual,
        descricao: detalhe.descricao ?? '',
        observacoesInternas: detalhe.observacoesInternas ?? '',
        anuncioTitulo: detalhe.anuncioTitulo ?? '',
        anuncioDescricao: detalhe.anuncioDescricao ?? '',
        publicarZapVivaReal: detalhe.publicarZapVivaReal,
        publicarOlx: detalhe.publicarOlx,
        publicarSite: detalhe.publicarSite,
      });
    } else {
      reset(vazio);
    }
    setDrawerAberto(true);
  };

  const podeEditar = hasRole('Admin', 'Corretor');

  return (
    <PageCard
      titulo="Imóveis"
      extra={
        podeEditar && (
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => abrirForm(null)}>
            Novo imóvel
          </Button>
        )
      }
    >
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ mb: 2 }} flexWrap="wrap">
        <TextField
          placeholder="Código, logradouro, bairro ou cidade"
          defaultValue={search}
          onKeyDown={(e) => {
            if (e.key === 'Enter') { setPagina(1); setSearch((e.target as HTMLInputElement).value); }
          }}
          sx={{ width: { xs: '100%', sm: 320 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }}
        />
        <TextField
          select label="Tipo" value={tipo ?? ''}
          onChange={(e) => { setPagina(1); setTipo(e.target.value || undefined); }}
          sx={{ width: { xs: '100%', sm: 170 } }}
        >
          <MenuItem value="">Todos</MenuItem>
          {Object.entries(TIPO_IMOVEL).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
        </TextField>
        <TextField
          select label="Status" value={status ?? ''}
          onChange={(e) => { setPagina(1); setStatus(e.target.value || undefined); }}
          sx={{ width: { xs: '100%', sm: 160 } }}
        >
          <MenuItem value="">Todos</MenuItem>
          {Object.entries(STATUS_IMOVEL).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
        </TextField>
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
          showTotal: (t) => `${t} imóvel(is)`,
        }}
        onRowClick={(r) => navigate(`/imoveis/${r.id}`)}
        tituloCartao={(r) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <Link to={`/imoveis/${r.id}`} onClick={(e) => e.stopPropagation()}>{r.codigo}</Link>
            <Chip size="small" label={STATUS_IMOVEL[r.status]} color={statusColor[r.status]} />
            <Chip
              size="small"
              label={r.finalidade === 'venda' ? 'Venda' : r.finalidade === 'ambas' ? 'Locação e venda' : 'Locação'}
              color={r.finalidade === 'venda' ? 'success' : r.finalidade === 'ambas' ? 'warning' : 'primary'}
              variant="outlined"
            />
          </Stack>
        )}
        colunas={[
          { title: 'Código', dataIndex: 'codigo', render: (c, r) => <Link to={`/imoveis/${r.id}`}>{c}</Link> },
          { title: 'Tipo', dataIndex: 'tipoImovel', render: (t: TipoImovel) => TIPO_IMOVEL[t] },
          { title: 'Endereço', dataIndex: 'endereco' },
          { title: 'Bairro', dataIndex: 'bairro' },
          { title: 'Status', dataIndex: 'status', render: (s: StatusImovel) => <Chip size="small" label={STATUS_IMOVEL[s]} color={statusColor[s]} /> },
          {
            title: 'Finalidade', dataIndex: 'finalidade',
            render: (f: FinalidadeImovel) => (
              <Chip
                size="small"
                label={f === 'venda' ? 'Venda' : f === 'ambas' ? 'Locação e venda' : 'Locação'}
                color={f === 'venda' ? 'success' : f === 'ambas' ? 'warning' : 'primary'}
                variant="outlined"
              />
            ),
          },
          { title: 'Quartos', dataIndex: 'quartos' },
          { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
          { title: 'Venda', dataIndex: 'valorVenda', render: (v: number | null) => (v ? brl(v) : '—') },
          { title: 'Condomínio', dataIndex: 'valorCondominio', render: brl },
          ...(podeEditar
            ? [{
                title: 'Ações',
                render: (_: unknown, r: ImovelResumo) => (
                  <Button size="small" onClick={(e) => { e.stopPropagation(); abrirForm(r); }}>editar</Button>
                ),
              }]
            : []),
        ]}
      />

      <Drawer
        anchor="right"
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        slotProps={{ paper: { sx: { width: { xs: '100%', sm: 640 } } } }}
      >
        <Box sx={{ p: { xs: 2, sm: 3 } }}>
          <Typography variant="h6">{editando ? `Editar — ${editando.codigo}` : 'Novo imóvel'}</Typography>
          <Divider sx={{ my: 2 }} />
          <Stack component="form" spacing={2} onSubmit={handleSubmit((v) => salvar.mutate(v))}>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoSelect
                control={control} name="tipoImovel" label="Tipo"
                options={Object.entries(TIPO_IMOVEL).map(([v, l]) => ({ value: v, label: l }))}
                rules={{ required: 'Obrigatório' }}
              />
              <CampoSelect
                control={control} name="proprietarioId" label="Proprietário"
                options={(proprietarios?.items ?? []).map((p) => ({ value: p.id, label: p.nome }))}
                rules={{ required: 'Obrigatório' }}
              />
            </Box>
            <CampoTexto control={control} name="logradouro" label="Logradouro" rules={{ required: 'Obrigatório' }} />
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="numero" label="Número" rules={{ required: 'Obrigatório' }} />
              <CampoTexto control={control} name="complemento" label="Complemento" />
              <CampoTexto control={control} name="cep" label="CEP" />
            </Box>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '2fr 2fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="bairro" label="Bairro" rules={{ required: 'Obrigatório' }} />
              <CampoTexto control={control} name="cidade" label="Cidade" rules={{ required: 'Obrigatório' }} />
              <CampoTexto control={control} name="uf" label="UF" rules={{ required: 'Obrigatório' }} />
            </Box>
            <CampoTexto control={control} name="condominioNome" label="Nome do condomínio" />
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr 1fr' }, gap: 2 }}>
              <CampoNumero control={control} name="quartos" label="Quartos" min={0} step={1} />
              <CampoNumero control={control} name="banheiros" label="Banheiros" min={0} step={1} />
              <CampoNumero control={control} name="vagas" label="Vagas" min={0} step={1} />
            </Box>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoNumero control={control} name="areaUtil" label="Área útil (m²)" min={0} />
              <CampoNumero control={control} name="areaTotal" label="Área total (m²)" min={0} />
            </Box>
            <CampoSelect
              control={control} name="finalidade" label="Finalidade"
              options={[
                { value: 'locacao', label: 'Locação' },
                { value: 'venda', label: 'Venda' },
                { value: 'ambas', label: 'Locação e venda' },
              ]}
              rules={{ required: 'Obrigatório' }}
            />

            <Typography variant="subtitle2" color="text.secondary">Valores</Typography>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr 1fr' }, gap: 2 }}>
              {finalidade !== 'venda' && (
                <CampoNumero control={control} name="valorAluguel" label="Aluguel" prefix="R$" min={0.01} />
              )}
              {finalidade !== 'locacao' && (
                <CampoNumero control={control} name="valorVenda" label="Preço de venda" prefix="R$" min={0.01} />
              )}
              <CampoNumero control={control} name="valorCondominio" label="Condomínio" prefix="R$" min={0} />
            </Box>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoNumero control={control} name="valorIptu" label="IPTU" prefix="R$" min={0} />
              <CampoNumero control={control} name="taxaAdministracaoPercentual" label="Taxa de administração (%)" suffix="%" min={0} max={100} />
            </Box>

            <CampoTexto control={control} name="descricao" label="Descrição" multiline rows={3} />
            <CampoTexto control={control} name="observacoesInternas" label="Observações internas" multiline rows={2} />

            <Typography variant="subtitle2" color="text.secondary">Anúncio e publicação</Typography>
            <CampoTexto control={control} name="anuncioTitulo" label="Título do anúncio" helperText="Usado nos portais e no site. Se vazio, usa um título automático." />
            <CampoTexto control={control} name="anuncioDescricao" label="Texto do anúncio" multiline rows={3} />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
              <CampoCheckbox control={control} name="publicarZapVivaReal" label="Zap / VivaReal" />
              <CampoCheckbox control={control} name="publicarOlx" label="OLX" />
              <CampoCheckbox control={control} name="publicarSite" label="Site (API pública)" />
            </Stack>
            <Typography variant="caption" color="text.secondary">
              Imóvel locado sai automaticamente dos feeds e da API pública (RF-PORT-01).
            </Typography>

            <Stack direction="row" spacing={1}>
              <Button type="submit" variant="contained" disabled={salvar.isPending}>
                {salvar.isPending ? 'Salvando…' : 'Salvar'}
              </Button>
              <Button onClick={() => setDrawerAberto(false)}>Cancelar</Button>
            </Stack>
          </Stack>
        </Box>
      </Drawer>
    </PageCard>
  );
}
