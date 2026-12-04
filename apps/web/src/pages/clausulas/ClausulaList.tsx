import { useState } from 'react';
import {
  Box,
  Button,
  Chip,
  Divider,
  Drawer,
  FormControlLabel,
  Switch,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import { Controller, useForm } from 'react-hook-form';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ClausulasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Clausula, ClausulaInput } from '../../api/types';
import { dtHora } from '../../utils/format';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import PageCard from '../../ui/PageCard';
import Confirmar from '../../ui/Confirmar';
import { useToast } from '../../ui/Toast';
import { CampoNumero, CampoTexto } from '../../ui/fields';

export default function ClausulaList() {
  const toast = useToast();
  const qc = useQueryClient();
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<Clausula | null>(null);
  const { control, handleSubmit, reset } = useForm<ClausulaInput>({
    defaultValues: { titulo: '', texto: '', ordem: 100, ativa: true },
  });

  const { data, isLoading } = useQuery({ queryKey: ['clausulas'], queryFn: () => ClausulasApi.listar() });

  const salvar = useMutation({
    mutationFn: (values: ClausulaInput) =>
      editando ? ClausulasApi.atualizar(editando.id, values) : ClausulasApi.criar(values),
    onSuccess: (c) => {
      toast.success(`Cláusula salva (versão ${c.versao}).`);
      qc.invalidateQueries({ queryKey: ['clausulas'] });
      setDrawerAberto(false);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const alternarAtiva = useMutation({
    mutationFn: (c: Clausula) => ClausulasApi.atualizar(c.id, { titulo: c.titulo, texto: c.texto, ordem: c.ordem, ativa: !c.ativa }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['clausulas'] }),
    onError: (e) => toast.error(apiError(e).title),
  });

  const abrirForm = (c: Clausula | null) => {
    setEditando(c);
    reset(c ? { titulo: c.titulo, texto: c.texto, ordem: c.ordem, ativa: c.ativa } : { titulo: '', texto: '', ordem: 100, ativa: true });
    setDrawerAberto(true);
  };

  return (
    <PageCard
      titulo="Biblioteca de cláusulas"
      extra={
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => abrirForm(null)}>
          Nova cláusula
        </Button>
      }
    >
      <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
        Cláusulas versionadas — o texto consolidado no contrato gerado nunca é alterado retroativamente.
      </Typography>

      <TabelaResponsiva
        rowKey="id"
        carregando={isLoading}
        dados={data ?? []}
        tituloCartao={(c) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <Chip label={c.ordem} size="small" />
            <span>{c.titulo}</span>
            <Chip label={`v${c.versao}`} size="small" variant="outlined" />
          </Stack>
        )}
        colunas={[
          { title: 'Ordem', dataIndex: 'ordem' },
          { title: 'Título', dataIndex: 'titulo' },
          {
            title: 'Texto', dataIndex: 'texto',
            render: (t: string) => (
              <Typography variant="body2" sx={{ maxWidth: 480, display: '-webkit-box', WebkitLineClamp: 2, WebkitBoxOrient: 'vertical', overflow: 'hidden' }}>
                {t}
              </Typography>
            ),
          },
          { title: 'Versão', dataIndex: 'versao', render: (v: number) => <Chip label={`v${v}`} size="small" /> },
          {
            title: 'Ativa', dataIndex: 'ativa',
            render: (_: unknown, c: Clausula) => (
              <Confirmar
                titulo={c.ativa ? 'Desativar esta cláusula?' : 'Reativar esta cláusula?'}
                descricao={c.ativa ? 'Ela deixa de aparecer no wizard de contratos.' : 'Ela volta a aparecer no wizard de contratos.'}
                onConfirm={() => alternarAtiva.mutate(c)}
              >
                <Switch checked={c.ativa} />
              </Confirmar>
            ),
          },
          { title: 'Atualizada', dataIndex: 'atualizadoEm', render: dtHora },
          {
            title: 'Ações',
            render: (_: unknown, c: Clausula) => (
              <Button size="small" onClick={() => abrirForm(c)}>editar</Button>
            ),
          },
        ]}
      />

      <Drawer
        anchor="right"
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        slotProps={{ paper: { sx: { width: { xs: '100%', sm: 520 } } } }}
      >
        <Box sx={{ p: { xs: 2, sm: 3 } }}>
          <Typography variant="h6">{editando ? `Editar — ${editando.titulo}` : 'Nova cláusula'}</Typography>
          <Divider sx={{ my: 2 }} />
          <Stack component="form" spacing={2} onSubmit={handleSubmit((v) => salvar.mutate(v))}>
            <CampoTexto control={control} name="titulo" label="Título" rules={{ required: 'Obrigatório' }} placeholder="Ex.: Da conservação do imóvel" />
            <CampoNumero control={control} name="ordem" label="Ordem de exibição" min={0} step={1} rules={{ required: 'Obrigatório' }} />
            <CampoTexto control={control} name="texto" label="Texto" multiline rows={6} rules={{ required: 'Obrigatório' }} />
            <Controller
              control={control}
              name="ativa"
              render={({ field }) => (
                <FormControlLabel
                  control={<Switch checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                  label="Ativa"
                />
              )}
            />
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
