import { useState } from 'react';
import {
  Box,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  FormControlLabel,
  FormLabel,
  MenuItem,
  Radio,
  RadioGroup,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import DownloadIcon from '@mui/icons-material/DownloadOutlined';
import UploadIcon from '@mui/icons-material/UploadFileOutlined';
import { DatePicker } from '@mui/x-date-pickers/DatePicker';
import dayjs from 'dayjs';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { DocumentosApi, PessoasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { ChecklistItem, Documento, DocumentoStatus, DocumentoTipo } from '../../api/types';
import { DOC_STATUS, DOC_TIPO, docStatusColor, dt, dtHora, papeisLabel, TIPO_PESSOA } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import PageCard from '../../ui/PageCard';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import { useToast } from '../../ui/Toast';

function AnaliseModal({ documento, onClose }: { documento: Documento | null; onClose: () => void }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [status, setStatus] = useState<DocumentoStatus>('aprovado');
  const [observacao, setObservacao] = useState('');

  const analisar = useMutation({
    mutationFn: () => DocumentosApi.analisar(documento!.id, status, observacao || null),
    onSuccess: (doc) => {
      toast.success(`Documento ${DOC_STATUS[doc.status].toLowerCase()}.`);
      qc.invalidateQueries({ queryKey: ['pessoa'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      onClose();
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  return (
    <Dialog open={!!documento} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Análise — {documento ? DOC_TIPO[documento.tipo] : ''}</DialogTitle>
      <DialogContent>
        {documento && (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Typography variant="body2">
              Arquivo: <strong>{documento.nomeArquivoOriginal}</strong> ({Math.round(documento.tamanhoBytes / 1024)} KB)
            </Typography>
            <FormControl>
              <FormLabel>Resultado</FormLabel>
              <RadioGroup row value={status} onChange={(e) => setStatus(e.target.value as DocumentoStatus)}>
                <FormControlLabel value="aprovado" control={<Radio />} label="Aprovar" />
                <FormControlLabel value="rejeitado" control={<Radio />} label="Rejeitar" />
              </RadioGroup>
            </FormControl>
            <TextField
              select label="Observação (opcional)" value={observacao}
              onChange={(e) => setObservacao(e.target.value)}
            >
              <MenuItem value="">—</MenuItem>
              <MenuItem value="Documento legível e válido.">Documento legível e válido.</MenuItem>
              <MenuItem value="Ilegível — reenviar em melhor qualidade.">Ilegível — reenviar em melhor qualidade.</MenuItem>
              <MenuItem value="Fora da validade — reenviar atualizado.">Fora da validade — reenviar atualizado.</MenuItem>
              <MenuItem value="Dados não conferem com o cadastro.">Dados não conferem com o cadastro.</MenuItem>
            </TextField>
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Cancelar</Button>
        <Button variant="contained" onClick={() => analisar.mutate()} disabled={analisar.isPending}>
          Registrar análise
        </Button>
      </DialogActions>
    </Dialog>
  );
}

function UploadModal({
  pessoaId, tipoInicial, onClose,
}: {
  pessoaId: number;
  tipoInicial: DocumentoTipo | null;
  onClose: () => void;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const [tipo, setTipo] = useState<DocumentoTipo | undefined>(tipoInicial ?? undefined);
  const [validade, setValidade] = useState<dayjs.Dayjs | null>(null);
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [nomeArquivo, setNomeArquivo] = useState('');

  const enviar = useMutation({
    mutationFn: () => DocumentosApi.enviar(pessoaId, tipo!, validade ? validade.format('YYYY-MM-DD') : null, arquivo!).then(() => undefined),
    onSuccess: () => {
      toast.success('Documento enviado para análise.');
      qc.invalidateQueries({ queryKey: ['pessoa'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      onClose();
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  return (
    <Dialog open onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>Enviar documento</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <TextField select label="Tipo de documento" value={tipo ?? ''} onChange={(e) => setTipo(e.target.value as DocumentoTipo)}>
            <MenuItem value="">—</MenuItem>
            {Object.entries(DOC_TIPO).map(([v, l]) => <MenuItem key={v} value={v}>{l}</MenuItem>)}
          </TextField>
          <DatePicker
            label="Validade (comprovantes)"
            value={validade}
            onChange={setValidade}
            slotProps={{ textField: { size: 'small', fullWidth: true } }}
          />
          <Button component="label" variant="outlined" startIcon={<UploadIcon />} sx={{ alignSelf: 'flex-start' }}>
            Selecionar arquivo (PDF/JPG/PNG, até 15 MB)
            <input
              hidden
              type="file"
              accept=".pdf,.jpg,.jpeg,.png"
              onChange={(e) => {
                const f = e.target.files?.[0] ?? null;
                setArquivo(f);
                setNomeArquivo(f?.name ?? '');
              }}
            />
          </Button>
          {nomeArquivo && <Typography variant="caption" color="text.secondary">{nomeArquivo}</Typography>}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Cancelar</Button>
        <Button variant="contained" onClick={() => enviar.mutate()} disabled={!tipo || !arquivo || enviar.isPending}>
          Enviar
        </Button>
      </DialogActions>
    </Dialog>
  );
}

export default function PessoaDetail() {
  const { id } = useParams<{ id: string }>();
  const { hasRole } = useAuth();
  const toast = useToast();
  const [analise, setAnalise] = useState<Documento | null>(null);
  const [uploadAberto, setUploadAberto] = useState(false);
  const [uploadTipo, setUploadTipo] = useState<DocumentoTipo | null>(null);

  const pessoaId = Number(id);
  // RBAC: checklist and document history are restricted to Admin/Corretor (RF-AUT-03).
  const podeAnalisar = hasRole('Admin', 'Corretor');
  const { data: pessoa } = useQuery({ queryKey: ['pessoa', pessoaId], queryFn: () => PessoasApi.obter(pessoaId) });
  const { data: checklist } = useQuery({
    queryKey: ['pessoa', pessoaId, 'checklist'],
    queryFn: () => PessoasApi.checklist(pessoaId),
    enabled: podeAnalisar,
  });
  const { data: documentos } = useQuery({
    queryKey: ['pessoa', pessoaId, 'documentos'],
    queryFn: () => PessoasApi.documentos(pessoaId),
    enabled: podeAnalisar,
  });
  const baixarDoc = useMutation({
    mutationFn: (docId: number) => DocumentosApi.baixar(docId),
    onError: (e) => toast.error(apiError(e).title),
  });

  if (!pessoa) return <PageCard><Typography>Carregando…</Typography></PageCard>;

  const abrirUpload = (tipo: DocumentoTipo | null) => {
    setUploadTipo(tipo);
    setUploadAberto(true);
  };

  return (
    <Stack spacing={3}>
      <PageCard
        titulo={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <span>{pessoa.nome}</span>
            <Chip size="small" color="info" label={papeisLabel(pessoa.papeis)} />
            {pessoa.pendencias > 0 && <Chip size="small" color="error" label={`${pessoa.pendencias} pendência(s) documental(is)`} />}
          </Stack>
        }
        extra={podeAnalisar && (
          <Button variant="contained" startIcon={<UploadIcon />} onClick={() => abrirUpload(null)}>
            Enviar documento
          </Button>
        )}
      >
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
          {[
            ['Tipo', TIPO_PESSOA[pessoa.tipoPessoa]],
            ['Documento', pessoa.cpfCnpj ?? '—'],
            ['RG', `${pessoa.rg ?? '—'} ${pessoa.orgaoEmissor ?? ''}`],
            ['E-mail', pessoa.email ?? '—'],
            ['Telefone', pessoa.telefone ?? '—'],
            ['Profissão', pessoa.profissao ?? '—'],
          ].map(([rotulo, valor]) => (
            <Box key={rotulo}>
              <Typography variant="caption" color="text.secondary">{rotulo}</Typography>
              <Typography variant="body2">{valor}</Typography>
            </Box>
          ))}
          <Box sx={{ gridColumn: { xs: 'span 1', md: 'span 3' } }}>
            <Typography variant="caption" color="text.secondary">Endereço</Typography>
            <Typography variant="body2">
              {pessoa.enderecoLogradouro
                ? `${pessoa.enderecoLogradouro}, ${pessoa.enderecoNumero ?? 's/n'}${pessoa.enderecoComplemento ? ` — ${pessoa.enderecoComplemento}` : ''}, ${pessoa.enderecoBairro ?? ''}, ${pessoa.enderecoCidade ?? ''}/${pessoa.enderecoUf ?? ''} — CEP ${pessoa.enderecoCep ?? ''}`
                : '—'}
            </Typography>
          </Box>
          {pessoa.observacoes && (
            <Box sx={{ gridColumn: { xs: 'span 1', md: 'span 3' } }}>
              <Typography variant="caption" color="text.secondary">Observações</Typography>
              <Typography variant="body2">{pessoa.observacoes}</Typography>
            </Box>
          )}
        </Box>
      </PageCard>

      {checklist && (
        <PageCard
          titulo="Análise cadastral — checklist"
          extra={<Typography variant="caption" color="text.secondary">RG ou CNH: um dos dois basta para identificação</Typography>}
        >
          <TabelaResponsiva
            rowKey="tipo"
            dados={checklist.itens}
            tituloCartao={(r) => (
              <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                <span>{DOC_TIPO[r.tipo]}</span>
                {r.exigido && <Chip size="small" label="exigido" />}
              </Stack>
            )}
            colunas={[
              {
                title: 'Documento', dataIndex: 'tipo',
                render: (t: DocumentoTipo, r: ChecklistItem) => (
                  <Stack direction="row" spacing={1} alignItems="center">
                    {DOC_TIPO[t]}
                    {r.exigido && <Chip size="small" label="exigido" />}
                  </Stack>
                ),
              },
              {
                title: 'Situação', dataIndex: 'status',
                render: (s: DocumentoStatus | null) =>
                  s ? <Chip size="small" label={DOC_STATUS[s]} color={docStatusColor(s)} /> : <Chip size="small" label="nenhum envio" />,
              },
              { title: 'Validade', dataIndex: 'validade', render: (v: string | null) => (v ? dt(v) : '—') },
              {
                title: 'Pendente', dataIndex: 'pendente',
                render: (p: boolean) => (p ? <Chip size="small" color="error" label="bloqueia contrato" /> : <Chip size="small" color="success" label="OK" />),
              },
              {
                title: 'Ações',
                render: (_: unknown, r: ChecklistItem) => (
                  <Stack direction="row" spacing={1}>
                    <Button size="small" onClick={() => abrirUpload(r.tipo)}>enviar novo</Button>
                    {r.documentoId && <Button size="small" onClick={() => baixarDoc.mutate(r.documentoId!)}>abrir</Button>}
                  </Stack>
                ),
              },
            ]}
          />
        </PageCard>
      )}

      {podeAnalisar && (
        <PageCard titulo="Histórico de documentos">
          <TabelaResponsiva
            rowKey="id"
            dados={documentos ?? []}
            tituloCartao={(d) => (
              <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                <span>{DOC_TIPO[d.tipo]}</span>
                <Chip size="small" label={DOC_STATUS[d.status]} color={docStatusColor(d.status)} />
              </Stack>
            )}
            colunas={[
              { title: 'Tipo', dataIndex: 'tipo', render: (t: DocumentoTipo) => DOC_TIPO[t] },
              { title: 'Status', dataIndex: 'status', render: (s: DocumentoStatus) => <Chip size="small" label={DOC_STATUS[s]} color={docStatusColor(s)} /> },
              { title: 'Arquivo', dataIndex: 'nomeArquivoOriginal' },
              { title: 'Enviado', dataIndex: 'enviadoEm', render: dtHora },
              { title: 'Analisado', dataIndex: 'analisadoEm', render: (v, r) => (v ? `${dtHora(v)} — ${r.analisadoPorNome ?? ''}` : '—') },
              { title: 'Validade', dataIndex: 'validade', render: (v: string | null) => (v ? dt(v) : '—') },
              {
                title: 'Ações',
                render: (_: unknown, d: Documento) => (
                  <Stack direction="row" spacing={1}>
                    <Button size="small" startIcon={<DownloadIcon />} onClick={() => baixarDoc.mutate(d.id)}>abrir</Button>
                    {podeAnalisar && d.status !== 'aprovado' && <Button size="small" onClick={() => setAnalise(d)}>analisar</Button>}
                  </Stack>
                ),
              },
            ]}
          />
        </PageCard>
      )}

      <AnaliseModal documento={analise} onClose={() => setAnalise(null)} />
      {uploadAberto && (
        <UploadModal pessoaId={pessoaId} tipoInicial={uploadTipo} onClose={() => setUploadAberto(false)} />
      )}
    </Stack>
  );
}
