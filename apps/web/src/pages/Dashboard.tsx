import { Card, Col, Empty, Row, Space, Statistic, Tag, Typography } from 'antd';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { DashboardApi } from '../api/endpoints';
import { brl, competencia, DOC_TIPO, dt, MENSALIDADE_STATUS, papeisLabel, statusColor } from '../utils/format';
import type { Dashboard as DashboardData, MensalidadeStatus } from '../api/types';
import TabelaResponsiva from '../components/TabelaResponsiva';

export default function Dashboard() {
  const { data, isLoading } = useQuery<DashboardData>({ queryKey: ['dashboard'], queryFn: DashboardApi.montar });

  if (!data) {
    return <Card loading={isLoading} style={{ minHeight: 300 }} />;
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 24 }}>
      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="Imóveis disponíveis" value={data.imoveisDisponiveis} /></Card></Col>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="Imóveis locados" value={data.imoveisLocados} /></Card></Col>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="Contratos ativos" value={data.contratosAtivos} /></Card></Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title="Leads novos"
              value={data.leadsNovos}
              valueStyle={data.leadsNovos > 0 ? { color: '#d97706' } : undefined}
              suffix={data.leadsNovos > 0 ? <Link to="/leads"> →</Link> : undefined}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="Receita prevista do mês" value={data.receitaMensalPrevista} precision={2} prefix="R$" valueStyle={{ color: '#166534' }} /></Card></Col>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="A vencer (30 dias)" value={data.mensalidadesAVencer} suffix={`— ${brl(data.valorAVencer)}`} /></Card></Col>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="Vencidas" value={data.mensalidadesVencidas} valueStyle={{ color: '#dc2626' }} suffix={`— ${brl(data.valorVencido)}`} /></Card></Col>
        <Col xs={24} sm={12} lg={6}><Card><Statistic title="Arrecadado no mês" value={data.arrecadadoMesAtual} precision={2} prefix="R$" /></Card></Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Typography.Text type="secondary" style={{ fontSize: 12 }}>Arrecadação (6 meses)</Typography.Text>
            <div style={{ marginTop: 8 }}>
              {data.arrecadacaoUltimos6Meses.map((m) => (
                <div key={m.competencia} style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12 }}>
                  <span>{competencia(`${m.competencia}-01`)}</span>
                  <span>{brl(m.valorArrecadado)}</span>
                </div>
              ))}
            </div>
          </Card>
        </Col>
      </Row>

      <Card title="Próximas mensalidades" size="small">
        {data.proximasMensalidades.length === 0 ? (
          <Empty description="Nada a vencer" image={Empty.PRESENTED_IMAGE_SIMPLE} />
        ) : (
          <TabelaResponsiva
            rowKey="mensalidadeId"
            dados={data.proximasMensalidades}
            tituloCartao={(m) => (
              <Space size={6} wrap>
                <span>{m.locatarioNome}</span>
                <Tag color={statusColor(m.status)}>{MENSALIDADE_STATUS[m.status]}</Tag>
              </Space>
            )}
            colunas={[
              { title: 'Locatário', dataIndex: 'locatarioNome' },
              { title: 'Imóvel', dataIndex: 'imovelEndereco' },
              { title: 'Vencimento', dataIndex: 'vencimento', render: dt },
              { title: 'Valor', dataIndex: 'valorTotal', render: brl },
              { title: 'Status', dataIndex: 'status', render: (s: MensalidadeStatus) => <Tag color={statusColor(s)}>{MENSALIDADE_STATUS[s]}</Tag> },
            ]}
          />
        )}
      </Card>

      <Row gutter={[16, 16]}>
        <Col xs={24} lg={12}>
          <Card title="Contratos expirando em 90 dias" size="small">
            {data.contratosAExpirar.length === 0 ? (
              <Empty description="Nenhum contrato expirando" image={Empty.PRESENTED_IMAGE_SIMPLE} />
            ) : (
              <TabelaResponsiva
                rowKey="contratoId"
                dados={data.contratosAExpirar}
                tituloCartao={(c) => (
                  <Space size={6} wrap>
                    <Link to={`/contratos/${c.contratoId}`}>{c.numero}</Link>
                    <Tag color={c.diasRestantes <= 30 ? 'orange' : 'default'}>{c.diasRestantes} dias</Tag>
                  </Space>
                )}
                colunas={[
                  {
                    title: 'Contrato', dataIndex: 'numero',
                    render: (n, r) => <Link to={`/contratos/${r.contratoId}`}>{n}</Link>,
                  },
                  { title: 'Locatário', dataIndex: 'locatarioNome' },
                  { title: 'Fim', dataIndex: 'dataFim', render: dt },
                  { title: 'Dias', dataIndex: 'diasRestantes', render: (d) => <Tag color={d <= 30 ? 'orange' : 'default'}>{d}</Tag> },
                ]}
              />
            )}
          </Card>
        </Col>
        <Col xs={24} lg={12}>
          <Card title="Pendências documentais (bloqueiam contratos)" size="small">
            {data.pendenciasDocumentais.length === 0 ? (
              <Empty description="Nenhuma pendência" image={Empty.PRESENTED_IMAGE_SIMPLE} />
            ) : (
              <TabelaResponsiva
                rowKey="pessoaId"
                dados={data.pendenciasDocumentais}
                tituloCartao={(p) => (
                  <Space size={6} wrap>
                    <Link to={`/pessoas/${p.pessoaId}`}>{p.nome}</Link>
                    <span>{papeisLabel(p.papeis)}</span>
                  </Space>
                )}
                colunas={[
                  {
                    title: 'Pessoa', dataIndex: 'nome',
                    render: (n, r) => <Link to={`/pessoas/${r.pessoaId}`}>{n}</Link>,
                  },
                  { title: 'Papéis', dataIndex: 'papeis', render: papeisLabel },
                  {
                    title: 'Faltando', dataIndex: 'tiposPendentes',
                    render: (tipos: string[]) => tipos.map((t) => <Tag key={t} color="red">{DOC_TIPO[t as keyof typeof DOC_TIPO] ?? t}</Tag>),
                  },
                ]}
              />
            )}
          </Card>
        </Col>
      </Row>
    </div>
  );
}
