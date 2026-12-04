import { useState } from 'react';
import {
  Box,
  Button,
  Chip,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import UploadIcon from '@mui/icons-material/UploadFileOutlined';
import StarIcon from '@mui/icons-material/StarBorder';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { ImoveisApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Foto } from '../../api/types';
import { brl, STATUS_IMOVEL, TIPO_IMOVEL, dt } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import AuthImage from '../../components/AuthImage';
import PageCard from '../../ui/PageCard';
import Confirmar from '../../ui/Confirmar';
import { useToast } from '../../ui/Toast';

const statusColor: Record<string, 'success' | 'info' | 'warning' | 'default'> = {
  disponivel: 'success', locado: 'info', reservado: 'warning', inativo: 'default',
};

function Campo({ rotulo, valor, span }: { rotulo: string; valor: React.ReactNode; span?: number }) {
  return (
    <Box sx={{ gridColumn: span ? { xs: 'span 1', md: `span ${span}` } : undefined }}>
      <Typography variant="caption" color="text.secondary">{rotulo}</Typography>
      <Typography component="div" variant="body2" sx={{ wordBreak: 'break-word' }}>{valor}</Typography>
    </Box>
  );
}

export default function ImovelDetail() {
  const { id } = useParams<{ id: string }>();
  const { hasRole } = useAuth();
  const toast = useToast();
  const qc = useQueryClient();
  const imovelId = Number(id);
  const [arquivos, setArquivos] = useState<File[]>([]);

  const { data: imovel } = useQuery({ queryKey: ['imovel', imovelId], queryFn: () => ImoveisApi.obter(imovelId) });

  const uploadFotos = useMutation({
    mutationFn: () => ImoveisApi.adicionarFotos(imovelId, arquivos),
    onSuccess: () => {
      toast.success('Fotos enviadas.');
      setArquivos([]);
      qc.invalidateQueries({ queryKey: ['imovel', imovelId] });
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const definirCapa = useMutation({
    mutationFn: (fotoId: number) => ImoveisApi.definirCapa(imovelId, fotoId),
    onSuccess: () => { toast.success('Capa definida.'); qc.invalidateQueries({ queryKey: ['imovel', imovelId] }); },
    onError: (e) => toast.error(apiError(e).title),
  });

  const removerFoto = useMutation({
    mutationFn: (fotoId: number) => ImoveisApi.removerFoto(imovelId, fotoId),
    onSuccess: () => { toast.success('Foto removida.'); qc.invalidateQueries({ queryKey: ['imovel', imovelId] }); },
    onError: (e) => toast.error(apiError(e).title),
  });

  if (!imovel) return <PageCard><Typography>Carregando…</Typography></PageCard>;

  const podeEditar = hasRole('Admin', 'Corretor');

  return (
    <Stack spacing={3}>
      <PageCard
        titulo={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <span>{imovel.codigo} — {imovel.logradouro}, {imovel.numero}</span>
            <Chip size="small" label={STATUS_IMOVEL[imovel.status]} color={statusColor[imovel.status]} />
          </Stack>
        }
      >
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
          <Campo rotulo="Tipo" valor={TIPO_IMOVEL[imovel.tipoImovel]} />
          <Campo rotulo="Proprietário" valor={imovel.proprietario.nome} />
          <Campo rotulo="Condomínio" valor={imovel.condominioNome ?? '—'} />
          <Campo rotulo="Bairro/Cidade" valor={`${imovel.bairro} — ${imovel.cidade}/${imovel.uf}`} />
          <Campo rotulo="CEP" valor={imovel.cep} />
          <Campo rotulo="Complemento" valor={imovel.complemento ?? '—'} />
          <Campo rotulo="Quartos" valor={imovel.quartos} />
          <Campo rotulo="Banheiros" valor={imovel.banheiros} />
          <Campo rotulo="Vagas" valor={imovel.vagas} />
          <Campo rotulo="Área útil/total" valor={`${imovel.areaUtil ?? '—'} / ${imovel.areaTotal ?? '—'} m²`} />
          <Campo rotulo="Aluguel" valor={brl(imovel.valorAluguel)} />
          <Campo rotulo="Venda" valor={imovel.valorVenda ? brl(imovel.valorVenda) : '—'} />
          <Campo rotulo="Condomínio" valor={brl(imovel.valorCondominio)} />
          <Campo rotulo="IPTU" valor={brl(imovel.valorIptu)} />
          <Campo rotulo="Taxa adm." valor={`${imovel.taxaAdministracaoPercentual}%`} />
          <Campo rotulo="Cadastrado em" valor={dt(imovel.criadoEm)} />
          {imovel.descricao && <Campo rotulo="Descrição" valor={imovel.descricao} span={3} />}
          {imovel.observacoesInternas && <Campo rotulo="Observações internas" valor={imovel.observacoesInternas} span={3} />}
        </Box>
      </PageCard>

      <PageCard
        titulo="Fotos"
        extra={
          podeEditar && (
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} alignItems={{ xs: 'stretch', sm: 'center' }}>
              <Button component="label" variant="outlined" startIcon={<UploadIcon />}>
                Adicionar fotos (câmera ou galeria)
                <input
                  hidden
                  type="file"
                  accept="image/*"
                  capture="environment"
                  multiple
                  onChange={(e) => setArquivos((prev) => [...prev, ...Array.from(e.target.files ?? [])])}
                />
              </Button>
              {arquivos.length > 0 && (
                <Button variant="contained" onClick={() => uploadFotos.mutate()} disabled={uploadFotos.isPending}>
                  Enviar {arquivos.length} arquivo(s)
                </Button>
              )}
            </Stack>
          )
        }
      >
        {arquivos.length > 0 && (
          <Typography variant="caption" color="text.secondary" display="block" sx={{ mb: 1.5 }}>
            Pendentes: {arquivos.map((a) => a.name).join(', ')}
          </Typography>
        )}
        {imovel.fotos.length === 0 ? (
          <Typography variant="body2" color="text.secondary">Nenhuma foto cadastrada.</Typography>
        ) : (
          <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(170px, 1fr))', gap: 2 }}>
            {imovel.fotos.map((f: Foto) => (
              <Box key={f.id}>
                <Box sx={{ position: 'relative' }}>
                  <AuthImage fotoId={f.id} style={{ width: '100%', height: 130, objectFit: 'cover', borderRadius: 8 }} />
                  {f.capa && <Chip size="small" label="capa" color="warning" sx={{ position: 'absolute', top: 6, left: 6 }} />}
                </Box>
                {podeEditar && (
                  <Stack direction="row" spacing={1} sx={{ mt: 0.5 }} flexWrap="wrap">
                    {!f.capa && (
                      <Button size="small" startIcon={<StarIcon />} onClick={() => definirCapa.mutate(f.id)}>
                        capa
                      </Button>
                    )}
                    <Confirmar titulo="Remover esta foto?" onConfirm={() => removerFoto.mutate(f.id)}>
                      <Button size="small" color="error">remover</Button>
                    </Confirmar>
                  </Stack>
                )}
              </Box>
            ))}
          </Box>
        )}
      </PageCard>
    </Stack>
  );
}
