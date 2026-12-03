import { useState } from 'react';
import {
  App as AntApp, Button, Card, Col, Drawer, Form, Input, Modal,
  Row, Select, Space, Tag, Timeline, Typography,
} from 'antd';
import { PlusOutlined } from '@ant-design/icons';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { LeadsApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Lead, LeadManualInput, LeadResumo, LeadStatus } from '../../api/types';
import { dtHora, LEAD_ORIGEM, LEAD_STATUS, leadOrigemColor, leadStatusColor } from '../../utils/format';
import TabelaResponsiva from '../../components/TabelaResponsiva';

export default function LeadList() {
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [filtros, setFiltros] = useState<{ status?: string; origem?: string; search?: string }>({});
  const [pagina, setPagina] = useState(1);
  const [detalhe, setDetalhe] = useState<Lead | null>(null);
  const [manualAberto, setManualAberto] = useState(false);
  const [formManual] = Form.useForm<LeadManualInput>();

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
      message.success('Lead atualizado.');
      qc.invalidateQueries({ queryKey: ['leads'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDetalhe(await LeadsApi.obter(lead.id));
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const interagir = useMutation({
    mutationFn: (v: { id: number; texto: string }) => LeadsApi.interacao(v.id, v.texto),
    onSuccess: async (lead) => {
      message.success('Interação registrada.');
      qc.invalidateQueries({ queryKey: ['leads'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDetalhe(await LeadsApi.obter(lead.id));
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const criarManual = useMutation({
    mutationFn: (values: LeadManualInput) => LeadsApi.criar(values),
    onSuccess: () => {
      message.success('Lead registrado.');
      qc.invalidateQueries({ queryKey: ['leads'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setManualAberto(false);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  return (
    <Card
      title="Leads — pipeline de atendimento"
      extra={
        <Button type="primary" icon={<PlusOutlined />} onClick={() => { formManual.resetFields(); setManualAberto(true); }}>
          Registrar lead
        </Button>
      }
    >
      <Space className="filtros-responsivos" style={{ marginBottom: 16 }} wrap>
        <Select
          placeholder="Status" allowClear style={{ width: 170 }} value={filtros.status}
          onChange={(v) => { setPagina(1); setFiltros((f) => ({ ...f, status: v })); }}
          options={[{ value: 'todos', label: 'Todos' }, ...Object.entries(LEAD_STATUS).map(([v, l]) => ({ value: v, label: l }))]}
        />
        <Select
          placeholder="Origem" allowClear style={{ width: 140 }} value={filtros.origem}
          onChange={(v) => { setPagina(1); setFiltros((f) => ({ ...f, origem: v })); }}
          options={[{ value: 'todas', label: 'Todas' }, ...Object.entries(LEAD_ORIGEM).map(([v, l]) => ({ value: v, label: l }))]}
        />
        <Input.Search
          placeholder="Nome, e-mail ou telefone"
          allowClear style={{ width: 260 }}
          onSearch={(v) => { setPagina(1); setFiltros((f) => ({ ...f, search: v })); }}
        />
      </Space>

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
          <Space size={6} wrap>
            <span>{r.nome}</span>
            <Tag color={leadStatusColor(r.status)}>{LEAD_STATUS[r.status]}</Tag>
          </Space>
        )}
        colunas={[
          { title: 'Nome', dataIndex: 'nome' },
          { title: 'Contato', render: (_: unknown, r: LeadResumo) => r.email ?? r.telefone ?? '—' },
          { title: 'Origem', dataIndex: 'origem', render: (o: string) => <Tag color={leadOrigemColor(o)}>{LEAD_ORIGEM[o]}</Tag> },
          {
            title: 'Imóvel', dataIndex: 'imovelId',
            render: (_: unknown, r: LeadResumo) => (r.imovelId ? <Link to={`/imoveis/${r.imovelId}`} onClick={(e) => e.stopPropagation()}>{r.imovelCodigo}</Link> : '—'),
          },
          { title: 'Responsável', dataIndex: 'corretorNome' },
          { title: 'Status', dataIndex: 'status', render: (s: string) => <Tag color={leadStatusColor(s)}>{LEAD_STATUS[s]}</Tag> },
          { title: 'Recebido', dataIndex: 'criadoEm', render: dtHora },
        ]}
      />

      <Drawer
        open={!!detalhe}
        onClose={() => setDetalhe(null)}
        width={560}
        title={detalhe ? <Space>{detalhe.nome}<Tag color={leadStatusColor(detalhe.status)}>{LEAD_STATUS[detalhe.status]}</Tag></Space> : ''}
        destroyOnClose
      >
        {detalhe && (
          <Space direction="vertical" style={{ width: '100%' }} size="middle">
            <Row gutter={12}>
              <Col span={12}>
                <Typography.Text type="secondary">Origem</Typography.Text>
                <div><Tag color={leadOrigemColor(detalhe.origem)}>{LEAD_ORIGEM[detalhe.origem]}</Tag></div>
              </Col>
              <Col span={12}>
                <Typography.Text type="secondary">Recebido em</Typography.Text>
                <div>{dtHora(detalhe.criadoEm)}</div>
              </Col>
              <Col span={12} style={{ marginTop: 12 }}>
                <Typography.Text type="secondary">Contato</Typography.Text>
                <div>{detalhe.email ?? '—'}<br />{detalhe.telefone ?? '—'}</div>
              </Col>
              <Col span={12} style={{ marginTop: 12 }}>
                <Typography.Text type="secondary">Imóvel de interesse</Typography.Text>
                <div>
                  {detalhe.imovelId
                    ? <Link to={`/imoveis/${detalhe.imovelId}`}>{detalhe.imovelCodigo} — {detalhe.imovelEndereco}</Link>
                    : '—'}
                </div>
              </Col>
            </Row>

            {detalhe.mensagem && (
              <Card size="small" title="Mensagem do contato">
                <Typography.Paragraph style={{ margin: 0 }}>{detalhe.mensagem}</Typography.Paragraph>
              </Card>
            )}

            <Card size="small" title="Atendimento">
              <Space style={{ marginBottom: 12 }} wrap>
                <Select
                  value={detalhe.status}
                  style={{ width: 180 }}
                  onChange={(status) => atualizar.mutate({ id: detalhe.id, status, corretorResponsavelId: detalhe.corretorResponsavelId })}
                  options={Object.entries(LEAD_STATUS).map(([v, l]) => ({ value: v, label: l }))}
                />
                <Select
                  placeholder="Responsável"
                  allowClear
                  style={{ width: 200 }}
                  value={detalhe.corretorResponsavelId ?? undefined}
                  onChange={(id) => atualizar.mutate({ id: detalhe.id, status: detalhe.status, corretorResponsavelId: id ?? null })}
                  options={(corretores ?? []).map((c) => ({ value: c.id, label: c.nome }))}
                />
              </Space>
              <InteracaoInput onEnviar={(texto) => interagir.mutate({ id: detalhe.id, texto })} carregando={interagir.isPending} />
            </Card>

            <Card size="small" title="Histórico">
              <Timeline
                items={detalhe.interacoes.map((i) => ({
                  children: (
                    <div>
                      <Typography.Text strong style={{ fontSize: 12 }}>{i.usuarioNome}</Typography.Text>
                      <Typography.Text type="secondary" style={{ fontSize: 12 }}> — {dtHora(i.data)}</Typography.Text>
                      <Typography.Paragraph style={{ margin: 0 }}>{i.texto}</Typography.Paragraph>
                    </div>
                  ),
                }))}
              />
            </Card>
          </Space>
        )}
      </Drawer>

      <Modal
        open={manualAberto}
        title="Registrar lead manualmente"
        onCancel={() => setManualAberto(false)}
        onOk={() => formManual.submit()}
        confirmLoading={criarManual.isPending}
        okText="Registrar"
      >
        <Form form={formManual} layout="vertical" onFinish={(v) => criarManual.mutate(v)}>
          <Form.Item name="nome" label="Nome" rules={[{ required: true, message: 'Obrigatório' }]}>
            <Input />
          </Form.Item>
          <Row gutter={12}>
            <Col span={12}><Form.Item name="email" label="E-mail"><Input /></Form.Item></Col>
            <Col span={12}><Form.Item name="telefone" label="Telefone"><Input /></Form.Item></Col>
          </Row>
          <Form.Item
            name="origem" label="Origem" initialValue="manual" rules={[{ required: true }]}
          >
            <Select options={Object.entries(LEAD_ORIGEM).map(([v, l]) => ({ value: v, label: l }))} />
          </Form.Item>
          <Form.Item name="mensagem" label="Observações"><Input.TextArea rows={2} /></Form.Item>
        </Form>
        <Typography.Text type="secondary">
          Regras: informe ao menos e-mail ou telefone; mudanças de status ficam registradas no histórico.
        </Typography.Text>
      </Modal>
    </Card>
  );
}

function InteracaoInput({ onEnviar, carregando }: { onEnviar: (texto: string) => void; carregando: boolean }) {
  const [texto, setTexto] = useState('');
  return (
    <Space.Compact style={{ width: '100%' }}>
      <Input
        placeholder="Registrar interação (ex.: ligou, agendou visita…)"
        value={texto}
        onChange={(e) => setTexto(e.target.value)}
        onPressEnter={() => { if (texto.trim()) { onEnviar(texto.trim()); setTexto(''); } }}
      />
      <Button
        type="primary"
        loading={carregando}
        disabled={!texto.trim()}
        onClick={() => { onEnviar(texto.trim()); setTexto(''); }}
      >
        Registrar
      </Button>
    </Space.Compact>
  );
}
