import { useState } from 'react';
import { Button, Card, Select, Space, Table, Tag } from 'antd';
import { PlusOutlined } from '@ant-design/icons';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { ContratosApi } from '../../api/endpoints';
import type { ContratoStatus } from '../../api/types';
import { brl, CONTRATO_STATUS, contratoStatusColor, dt } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';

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
    <Card
      title="Contratos de locação"
      extra={
        podeCriar && (
          <Button type="primary" icon={<PlusOutlined />} onClick={() => navigate('/contratos/novo')}>
            Novo contrato
          </Button>
        )
      }
    >
      <Space style={{ marginBottom: 16 }}>
        <Select
          placeholder="Status"
          allowClear
          style={{ width: 160 }}
          value={status}
          onChange={(v) => { setPagina(1); setStatus(v); }}
          options={[
            { value: 'todos', label: 'Todos' },
            ...Object.entries(CONTRATO_STATUS).map(([v, l]) => ({ value: v, label: l })),
          ]}
        />
      </Space>

      <Table
        rowKey="id"
        loading={isLoading}
        dataSource={data?.items ?? []}
        pagination={{ current: pagina, pageSize: 20, total: data?.total ?? 0, onChange: setPagina, showTotal: (t) => `${t} contrato(s)` }}
        onRow={(r) => ({ onClick: () => navigate(`/contratos/${r.id}`), style: { cursor: 'pointer' } })}
        columns={[
          { title: 'Número', dataIndex: 'numero', render: (n, r) => <Link to={`/contratos/${r.id}`}>{n}</Link> },
          { title: 'Status', dataIndex: 'status', render: (s: ContratoStatus) => <Tag color={contratoStatusColor(s)}>{CONTRATO_STATUS[s]}</Tag> },
          { title: 'Imóvel', dataIndex: 'imovelEndereco' },
          { title: 'Locatário', dataIndex: 'locatarioNome' },
          { title: 'Início', dataIndex: 'dataInicio', render: dt },
          { title: 'Fim', dataIndex: 'dataFim', render: dt },
          { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
          { title: 'Mensal', dataIndex: 'valorTotal', render: brl },
          { title: 'Pendentes', dataIndex: 'mensalidadesPendentes' },
        ]}
      />
    </Card>
  );
}
