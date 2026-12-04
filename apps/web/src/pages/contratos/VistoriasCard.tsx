import { useState } from 'react';
import {
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  IconButton,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import CameraIcon from '@mui/icons-material/PhotoCameraOutlined';
import DeleteIcon from '@mui/icons-material/DeleteOutlined';
import { useFieldArray, useForm } from 'react-hook-form';
import dayjs from 'dayjs';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { VistoriasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Vistoria, VistoriaTipo } from '../../api/types';
import { dt, dtHora } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import PageCard from '../../ui/PageCard';
import Confirmar from '../../ui/Confirmar';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import { useToast } from '../../ui/Toast';
import { CampoData, CampoRadio, CampoTexto } from '../../ui/fields';

interface VistoriaFormValues {
  tipo: VistoriaTipo;
  data: dayjs.Dayjs;
  observacoesGerais?: string;
  acompanhanteLocatario?: string;
  itens: { comodo: string; descricao: string }[];
}

export default function VistoriasCard({ contratoId }: { contratoId: number }) {
  const { hasRole } = useAuth();
  const toast = useToast();
  const qc = useQueryClient();
  const [modalAberto, setModalAberto] = useState(false);
  const [arquivosPendentes, setArquivosPendentes] = useState<Record<number, File[]>>({});
  const { control, handleSubmit, reset } = useForm<VistoriaFormValues>({
    defaultValues: {
      tipo: 'entrada',
      data: dayjs(),
      observacoesGerais: '',
      acompanhanteLocatario: '',
      itens: [{ comodo: 'Sala', descricao: '' }],
    },
  });
  const { fields, append, remove } = useFieldArray({ control, name: 'itens' });

  const { data: vistorias } = useQuery({
    queryKey: ['vistorias', contratoId],
    queryFn: () => VistoriasApi.listar(contratoId),
  });

  const criar = useMutation({
    mutationFn: (v: VistoriaFormValues) =>
      VistoriasApi.criar(contratoId, {
        tipo: v.tipo,
        data: v.data.format('YYYY-MM-DD'),
        observacoesGerais: v.observacoesGerais || null,
        acompanhanteLocatario: v.acompanhanteLocatario || null,
        itens: v.itens,
      }),
    onSuccess: () => {
      toast.success('Vistoria agendada com laudo prévio.');
      qc.invalidateQueries({ queryKey: ['vistorias', contratoId] });
      setModalAberto(false);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const realizar = useMutation({
    mutationFn: (v: Vistoria) => VistoriasApi.realizar(v.id, {}),
    onSuccess: () => {
      toast.success('Vistoria registrada como realizada.');
      qc.invalidateQueries({ queryKey: ['vistorias', contratoId] });
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const enviarFotos = useMutation({
    mutationFn: (v: { vistoriaId: number; arquivos: File[] }) =>
      VistoriasApi.adicionarFotos(v.vistoriaId, v.arquivos),
    onSuccess: () => {
      toast.success('Fotos anexadas ao laudo.');
      setArquivosPendentes({});
      qc.invalidateQueries({ queryKey: ['vistorias', contratoId] });
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const podeGerir = hasRole('Admin', 'Corretor');

  const abrirModal = () => {
    reset({
      tipo: 'entrada',
      data: dayjs(),
      observacoesGerais: '',
      acompanhanteLocatario: '',
      itens: [{ comodo: 'Sala', descricao: '' }],
    });
    setModalAberto(true);
  };

  return (
    <PageCard
      titulo="Vistorias de entrada/saída"
      extra={podeGerir && (
        <Button variant="contained" startIcon={<AddIcon />} onClick={abrirModal}>
          Agendar vistoria
        </Button>
      )}
    >
      <TabelaResponsiva
        rowKey="id"
        dados={vistorias ?? []}
        vazio="Nenhuma vistoria registrada."
        tituloCartao={(v) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <Chip size="small" color={v.tipo === 'entrada' ? 'info' : 'error'} label={v.tipo === 'entrada' ? 'Entrada' : 'Saída'} />
            <span>{dt(v.data)}</span>
            <Chip
              size="small"
              color={v.status === 'realizada' ? 'success' : 'warning'}
              label={v.status === 'realizada' ? `realizada ${dtHora(v.realizadaEm)}` : 'agendada'}
            />
          </Stack>
        )}
        colunas={[
          {
            title: 'Tipo', dataIndex: 'tipo',
            render: (t: VistoriaTipo) => <Chip size="small" color={t === 'entrada' ? 'info' : 'error'} label={t === 'entrada' ? 'Entrada' : 'Saída'} />,
          },
          { title: 'Data', dataIndex: 'data', render: dt },
          {
            title: 'Status', dataIndex: 'status',
            render: (s: string, v: Vistoria) => (
              <Chip
                size="small"
                color={s === 'realizada' ? 'success' : 'warning'}
                label={s === 'realizada' ? `realizada ${dtHora(v.realizadaEm)}` : 'agendada'}
              />
            ),
          },
          {
            title: 'Laudo', render: (_: unknown, v: Vistoria) => (
              <Typography variant="body2">
                {v.itens.length} ambiente(s) · {v.fotos.length} foto(s){v.observacoesGerais ? ' · obs.' : ''}
              </Typography>
            ),
          },
          ...(podeGerir
            ? [{
                title: 'Ações',
                render: (_: unknown, v: Vistoria) => (
                  <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap alignItems="center">
                    <Button size="small" onClick={() => VistoriasApi.laudo(v)}>laudo PDF</Button>
                    {v.status === 'agendada' && (
                      <Confirmar titulo="Marcar como realizada?" onConfirm={() => realizar.mutate(v)}>
                        <Button size="small">realizada</Button>
                      </Confirmar>
                    )}
                    <Button component="label" size="small" startIcon={<CameraIcon />}>
                      fotos
                      <input
                        hidden
                        type="file"
                        accept="image/*"
                        capture="environment"
                        multiple
                        onChange={(e) => {
                          const novos = Array.from(e.target.files ?? []);
                          setArquivosPendentes((prev) => ({ ...prev, [v.id]: [...(prev[v.id] ?? []), ...novos] }));
                        }}
                      />
                    </Button>
                    {(arquivosPendentes[v.id]?.length ?? 0) > 0 && (
                      <Button size="small" variant="contained" onClick={() => enviarFotos.mutate({ vistoriaId: v.id, arquivos: arquivosPendentes[v.id] })}>
                        enviar {arquivosPendentes[v.id].length}
                      </Button>
                    )}
                  </Stack>
                ),
              }]
            : [{
                title: 'Laudo PDF',
                render: (_: unknown, v: Vistoria) => <Button size="small" onClick={() => VistoriasApi.laudo(v)}>laudo PDF</Button>,
              }]),
        ]}
      />

      <Dialog open={modalAberto} onClose={() => setModalAberto(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Agendar vistoria</DialogTitle>
        <DialogContent>
          <Stack component="form" spacing={2} sx={{ mt: 1 }} onSubmit={handleSubmit((v) => criar.mutate(v))}>
            <CampoRadio
              control={control} name="tipo" label="Tipo"
              options={[{ value: 'entrada', label: 'Entrada' }, { value: 'saida', label: 'Saída' }]}
            />
            <CampoData control={control} name="data" label="Data" rules={{ required: 'Obrigatório' }} />
            <CampoTexto control={control} name="acompanhanteLocatario" label="Acompanhante (locatário)" placeholder="Quem acompanha a vistoria" />
            <CampoTexto control={control} name="observacoesGerais" label="Observações gerais" multiline rows={2} />

            <Divider />
            <Typography variant="subtitle2">Ambientes do laudo</Typography>
            <Stack spacing={1.5}>
              {fields.map((campo, indice) => (
                <Stack key={campo.id} direction={{ xs: 'column', sm: 'row' }} spacing={1} alignItems={{ xs: 'stretch', sm: 'flex-start' }}>
                  <CampoTexto
                    control={control}
                    name={`itens.${indice}.comodo`}
                    label="Cômodo"
                    placeholder="Ex.: Sala"
                    rules={{ required: 'Cômodo' }}
                  />
                  <CampoTexto
                    control={control}
                    name={`itens.${indice}.descricao`}
                    label="Estado / observações"
                    placeholder="Descreva o estado"
                    rules={{ required: 'Descreva o estado' }}
                  />
                  {indice > 0 && (
                    <IconButton aria-label="Remover ambiente" onClick={() => remove(indice)} sx={{ mt: { sm: 1 } }}>
                      <DeleteIcon />
                    </IconButton>
                  )}
                </Stack>
              ))}
            </Stack>
            <Button variant="outlined" startIcon={<AddIcon />} onClick={() => append({ comodo: '', descricao: '' })}>
              Adicionar ambiente
            </Button>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setModalAberto(false)}>Cancelar</Button>
          <Button variant="contained" onClick={handleSubmit((v) => criar.mutate(v))} disabled={criar.isPending}>
            Agendar
          </Button>
        </DialogActions>
      </Dialog>
    </PageCard>
  );
}
