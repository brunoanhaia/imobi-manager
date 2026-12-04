import { useState } from 'react';
import {
  Box,
  Button,
  Checkbox,
  Chip,
  Divider,
  Drawer,
  FormControl,
  FormControlLabel,
  FormHelperText,
  FormLabel,
  MenuItem,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import SearchIcon from '@mui/icons-material/Search';
import InputAdornment from '@mui/material/InputAdornment';
import { Controller, useForm } from 'react-hook-form';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { PessoasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { PessoaInput, PessoaResumo } from '../../api/types';
import { papeisLabel, TIPO_PESSOA } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import PageCard from '../../ui/PageCard';
import { useToast } from '../../ui/Toast';
import { CampoSelect, CampoTexto } from '../../ui/fields';

const PAPEL_OPTIONS = [
  { value: 'proprietario', label: 'Proprietário' },
  { value: 'locatario', label: 'Locatário' },
  { value: 'fiador', label: 'Fiador' },
  { value: 'corretor', label: 'Corretor' },
];

type FormValues = PessoaInput & { papeisList: string[] };

const vazio: FormValues = {
  nome: '',
  tipoPessoa: 'fisica',
  cpfCnpj: '',
  rg: '',
  orgaoEmissor: '',
  nacionalidade: '',
  estadoCivil: '',
  profissao: '',
  email: '',
  telefone: '',
  enderecoLogradouro: '',
  enderecoNumero: '',
  enderecoComplemento: '',
  enderecoBairro: '',
  enderecoCidade: '',
  enderecoUf: '',
  enderecoCep: '',
  papeis: '',
  papeisList: [],
  observacoes: '',
};

export default function PessoaList() {
  const { hasRole } = useAuth();
  const toast = useToast();
  const qc = useQueryClient();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [papel, setPapel] = useState<string | undefined>();
  const [pagina, setPagina] = useState(1);
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<PessoaResumo | null>(null);
  const { control, handleSubmit, reset } = useForm<FormValues>({ defaultValues: vazio });

  const { data, isLoading } = useQuery({
    queryKey: ['pessoas', { search, papel, pagina }],
    queryFn: () =>
      PessoasApi.listar({
        search: search || undefined,
        papel: papel === 'todos' ? undefined : papel,
        pagina,
        tamanho: 20,
      }),
    placeholderData: keepPreviousData,
  });

  const salvar = useMutation({
    mutationFn: (values: FormValues) => {
      const { papeisList, ...resto } = values;
      const payload: PessoaInput = { ...resto, papeis: papeisList.join(', ') };
      return editando ? PessoasApi.atualizar(editando.id, payload) : PessoasApi.criar(payload);
    },
    onSuccess: () => {
      toast.success('Pessoa salva com sucesso.');
      qc.invalidateQueries({ queryKey: ['pessoas'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDrawerAberto(false);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const abrirForm = async (pessoa: PessoaResumo | null) => {
    setEditando(pessoa);
    if (pessoa) {
      const detalhe = await PessoasApi.obter(pessoa.id);
      reset({
        nome: detalhe.nome,
        tipoPessoa: detalhe.tipoPessoa,
        cpfCnpj: detalhe.cpfCnpj ?? '',
        rg: detalhe.rg ?? '',
        orgaoEmissor: detalhe.orgaoEmissor ?? '',
        nacionalidade: detalhe.nacionalidade ?? '',
        estadoCivil: detalhe.estadoCivil ?? '',
        profissao: detalhe.profissao ?? '',
        email: detalhe.email ?? '',
        telefone: detalhe.telefone ?? '',
        enderecoLogradouro: detalhe.enderecoLogradouro ?? '',
        enderecoNumero: detalhe.enderecoNumero ?? '',
        enderecoComplemento: detalhe.enderecoComplemento ?? '',
        enderecoBairro: detalhe.enderecoBairro ?? '',
        enderecoCidade: detalhe.enderecoCidade ?? '',
        enderecoUf: detalhe.enderecoUf ?? '',
        enderecoCep: detalhe.enderecoCep ?? '',
        papeis: detalhe.papeis,
        papeisList: detalhe.papeis.split(',').map((p) => p.trim()).filter(Boolean),
        observacoes: detalhe.observacoes ?? '',
      });
    } else {
      reset(vazio);
    }
    setDrawerAberto(true);
  };

  const podeEditar = hasRole('Admin', 'Corretor');

  return (
    <PageCard
      titulo="Pessoas"
      extra={
        podeEditar && (
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => abrirForm(null)}>
            Nova pessoa
          </Button>
        )
      }
    >
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ mb: 2 }}>
        <TextField
          placeholder="Nome, documento ou e-mail"
          defaultValue={search}
          onKeyDown={(e) => {
            if (e.key === 'Enter') { setPagina(1); setSearch((e.target as HTMLInputElement).value); }
          }}
          sx={{ width: { xs: '100%', sm: 300 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }}
        />
        <TextField
          select label="Papel" value={papel ?? ''}
          onChange={(e) => { setPagina(1); setPapel(e.target.value || undefined); }}
          sx={{ width: { xs: '100%', sm: 180 } }}
        >
          <MenuItem value="">Todos</MenuItem>
          {PAPEL_OPTIONS.map((o) => <MenuItem key={o.value} value={o.value}>{o.label}</MenuItem>)}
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
          showTotal: (t) => `${t} pessoa(s)`,
        }}
        onRowClick={(r) => navigate(`/pessoas/${r.id}`)}
        tituloCartao={(r) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <Link to={`/pessoas/${r.id}`} onClick={(e) => e.stopPropagation()}>{r.nome}</Link>
            <Chip size="small" label={r.ativo ? 'Ativo' : 'Inativo'} color={r.ativo ? 'default' : 'error'} />
          </Stack>
        )}
        colunas={[
          { title: 'Nome', dataIndex: 'nome', render: (n, r) => <Link to={`/pessoas/${r.id}`}>{n}</Link> },
          { title: 'Tipo', dataIndex: 'tipoPessoa', render: (t: keyof typeof TIPO_PESSOA) => TIPO_PESSOA[t] },
          { title: 'Documento', dataIndex: 'cpfCnpj' },
          { title: 'Telefone', dataIndex: 'telefone' },
          { title: 'Papéis', dataIndex: 'papeis', render: papeisLabel },
          {
            title: 'Docs', dataIndex: 'id',
            render: (_: unknown, r) => (
              <Chip size="small" label={r.ativo ? 'OK' : 'Inativo'} color={r.ativo ? 'default' : 'error'} />
            ),
          },
          ...(podeEditar
            ? [{
                title: 'Ações',
                render: (_: unknown, r: PessoaResumo) => (
                  <Button size="small" onClick={(e) => { e.stopPropagation(); abrirForm(r); }}>Editar</Button>
                ),
              }]
            : []),
        ]}
      />

      <Drawer
        anchor="right"
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        slotProps={{ paper: { sx: { width: { xs: '100%', sm: 560 } } } }}
      >
        <Box sx={{ p: { xs: 2, sm: 3 } }}>
          <Typography variant="h6">{editando ? `Editar — ${editando.nome}` : 'Nova pessoa'}</Typography>
          <Divider sx={{ my: 2 }} />
          <Stack component="form" spacing={2} onSubmit={handleSubmit((v) => salvar.mutate(v))}>
            <CampoTexto control={control} name="nome" label="Nome / Razão social" rules={{ required: 'Obrigatório' }} />
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoSelect
                control={control} name="tipoPessoa" label="Tipo"
                options={Object.entries(TIPO_PESSOA).map(([v, l]) => ({ value: v, label: l }))}
                rules={{ required: 'Obrigatório' }}
              />
              <CampoTexto control={control} name="cpfCnpj" label="CPF / CNPJ" placeholder="Somente números" />
            </Box>

            <Controller
              control={control}
              name="papeisList"
              rules={{ validate: (v) => (v?.length ? true : 'Informe ao menos um papel') }}
              render={({ field, fieldState }) => (
                <FormControl error={!!fieldState.error}>
                  <FormLabel sx={{ fontWeight: 600, fontSize: 13 }}>Papéis</FormLabel>
                  <Stack direction={{ xs: 'column', sm: 'row' }} flexWrap="wrap">
                    {PAPEL_OPTIONS.map((o) => (
                      <FormControlLabel
                        key={o.value}
                        control={(
                          <Checkbox
                            checked={field.value?.includes(o.value) ?? false}
                            onChange={(e) => {
                              const atual = field.value ?? [];
                              field.onChange(e.target.checked ? [...atual, o.value] : atual.filter((v) => v !== o.value));
                            }}
                          />
                        )}
                        label={o.label}
                      />
                    ))}
                  </Stack>
                  {fieldState.error && <FormHelperText>{fieldState.error.message}</FormHelperText>}
                </FormControl>
              )}
            />

            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="email" label="E-mail" type="email" />
              <CampoTexto control={control} name="telefone" label="Telefone" type="tel" />
            </Box>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="rg" label="RG" />
              <CampoTexto control={control} name="orgaoEmissor" label="Órgão emissor" />
            </Box>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="nacionalidade" label="Nacionalidade" />
              <CampoTexto control={control} name="estadoCivil" label="Estado civil" />
            </Box>
            <CampoTexto control={control} name="profissao" label="Profissão" />

            <Typography variant="subtitle2" color="text.secondary">Endereço</Typography>
            <CampoTexto control={control} name="enderecoLogradouro" label="Logradouro" />
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="enderecoNumero" label="Número" />
              <CampoTexto control={control} name="enderecoComplemento" label="Complemento" />
              <CampoTexto control={control} name="enderecoCep" label="CEP" />
            </Box>
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '2fr 2fr 1fr' }, gap: 2 }}>
              <CampoTexto control={control} name="enderecoBairro" label="Bairro" />
              <CampoTexto control={control} name="enderecoCidade" label="Cidade" />
              <CampoTexto control={control} name="enderecoUf" label="UF" />
            </Box>
            <CampoTexto control={control} name="observacoes" label="Observações" multiline rows={2} />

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
