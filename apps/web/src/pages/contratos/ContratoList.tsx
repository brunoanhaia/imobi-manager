import { useState } from 'react';
import {
  Button,
  Chip,
  MenuItem,
  TextField,
} from '@mui/material';
import { Stack } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { ContratosApi } from '../../api/endpoints';
import type { ContratoStatus } from '../../api/types';
import { brl, CONTRATO_STATUS, contratoStatusColor, dt } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import PageCard from '../../ui/PageCard';
import TabelaResponsiva from '../../components/TabelaResponsiva';

export default function ContratoList() {
  const { hasRole } = useAuth();
  const navigate = useNavigate();
  const [status, setStatus] = useState<string | undefined>();
  const [pagina, setPagina] = useState(1);

  const { data, isLoading } = useQuery({
    queryKey: ['contratos', { status, pagina }],
    queryFn: () =>
      ContratosApi.listar({ status: status === 'todos' ? undefined : status, pagina, tamanho: 20 }),
    placeholderData: keepPreviousData,
  });

  const podeCriar = hasRole('Admin', 'Corretor');

  return (
    <PageCard
      titulo="Contratos de locação"
      extra={
        podeCriar && (
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => navigate('/contratos/novo')}>
            Novo contrato
          </Button>
        )
      }
    >
      <Stack sx={{ mb: 2 }}>
        <TextField
          select
          label="Status"
          value={status ?? ''}
          onChange={(e) => { setPagina(1); setStatus(e.target.value || undefined); }}
          sx={{ width: { xs: '100%', sm: 200 } }}
        >
          <MenuItem value="">Todos</MenuItem>
          {Object.entries(CONTRATO_STATUS).map(([v, l]) => (
            <MenuItem key={v} value={v}>{l}</MenuItem>
          ))}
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
          showTotal: (t) => `${t} contrato(s)`,
        }}
        onRowClick={(r) => navigate(`/contratos/${r.id}`)}
        tituloCartao={(r) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <Link to={`/contratos/${r.id}`} onClick={(e) => e.stopPropagation()}>{r.numero}</Link>
            <Chip size="small" label={CONTRATO_STATUS[r.status]} color={contratoStatusColor(r.status)} />
          </Stack>
        )}
        colunas={[
          { title: 'Número', dataIndex: 'numero', render: (n, r) => <Link to={`/contratos/${r.id}`}>{n}</Link> },
          { title: 'Status', dataIndex: 'status', render: (s: ContratoStatus) => <Chip size="small" label={CONTRATO_STATUS[s]} color={contratoStatusColor(s)} /> },
          { title: 'Imóvel', dataIndex: 'imovelEndereco' },
          { title: 'Locatário', dataIndex: 'locatarioNome' },
          { title: 'Início', dataIndex: 'dataInicio', render: dt },
          { title: 'Fim', dataIndex: 'dataFim', render: dt },
          { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
          { title: 'Mensal', dataIndex: 'valorTotal', render: brl },
          { title: 'Pendentes', dataIndex: 'mensalidadesPendentes' },
        ]}
      />
    </PageCard>
  );
}
