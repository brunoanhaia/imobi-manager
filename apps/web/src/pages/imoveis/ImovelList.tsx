import { useState } from 'react';
import { App as AntApp, Button, Card, Checkbox, Col, Drawer, Form, Input, InputNumber, Row, Select, Space, Tag, Typography } from 'antd';
import { PlusOutlined } from '@ant-design/icons';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { ImoveisApi, PessoasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { FinalidadeImovel, ImovelInput, ImovelResumo, StatusImovel, TipoImovel } from '../../api/types';
import { brl, STATUS_IMOVEL, TIPO_IMOVEL } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';

const statusColor: Record<StatusImovel, string> = {
  disponivel: 'green', locado: 'blue', reservado: 'gold', inativo: 'default',
};

export default function ImovelList() {
  const { hasRole } = useAuth();
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [tipo, setTipo] = useState<string | undefined>();
  const [status, setStatus] = useState<string | undefined>();
  const [pagina, setPagina] = useState(1);
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<ImovelResumo | null>(null);
  const [form] = Form.useForm<ImovelInput>();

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
      message.success('Imóvel salvo com sucesso.');
      qc.invalidateQueries({ queryKey: ['imoveis'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDrawerAberto(false);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const abrirForm = async (imovel: ImovelResumo | null) => {
    setEditando(imovel);
    form.resetFields();
    if (imovel) {
      const detalhe = await ImoveisApi.obter(imovel.id);
      form.setFieldsValue(detalhe as never);
    }
    setDrawerAberto(true);
  };

  const podeEditar = hasRole('Admin', 'Corretor');

  return (
    <Card
      title="Imóveis"
      extra={
        podeEditar && (
          <Button type="primary" icon={<PlusOutlined />} onClick={() => abrirForm(null)}>
            Novo imóvel
          </Button>
        )
      }
    >
      <Space className="filtros-responsivos" style={{ marginBottom: 16 }} wrap>
        <Input.Search placeholder="Código, logradouro, bairro ou cidade" allowClear style={{ width: 300 }} onSearch={(v) => { setPagina(1); setSearch(v); }} />
        <Select
          placeholder="Tipo" allowClear style={{ width: 150 }} value={tipo}
          onChange={(v) => { setPagina(1); setTipo(v); }}
          options={[{ value: 'todos', label: 'Todos' }, ...Object.entries(TIPO_IMOVEL).map(([v, l]) => ({ value: v, label: l }))]}
        />
        <Select
          placeholder="Status" allowClear style={{ width: 130 }} value={status}
          onChange={(v) => { setPagina(1); setStatus(v); }}
          options={[{ value: 'todos', label: 'Todos' }, ...Object.entries(STATUS_IMOVEL).map(([v, l]) => ({ value: v, label: l }))]}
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
          showTotal: (t) => `${t} imóvel(is)`,
        }}
        onRowClick={(r) => navigate(`/imoveis/${r.id}`)}
        tituloCartao={(r) => (
          <Space size={6} wrap>
            <Link to={`/imoveis/${r.id}`} onClick={(e) => e.stopPropagation()}>{r.codigo}</Link>
            <Tag color={statusColor[r.status]}>{STATUS_IMOVEL[r.status]}</Tag>
            <Tag color={r.finalidade === 'venda' ? 'green' : r.finalidade === 'ambas' ? 'gold' : 'blue'}>
              {r.finalidade === 'venda' ? 'Venda' : r.finalidade === 'ambas' ? 'Locação e venda' : 'Locação'}
            </Tag>
          </Space>
        )}
        colunas={[
          { title: 'Código', dataIndex: 'codigo', render: (c, r) => <Link to={`/imoveis/${r.id}`}>{c}</Link> },
          { title: 'Tipo', dataIndex: 'tipoImovel', render: (t: TipoImovel) => TIPO_IMOVEL[t] },
          { title: 'Endereço', dataIndex: 'endereco' },
          { title: 'Bairro', dataIndex: 'bairro' },
          { title: 'Status', dataIndex: 'status', render: (s: StatusImovel) => <Tag color={statusColor[s]}>{STATUS_IMOVEL[s]}</Tag> },
          {
            title: 'Finalidade', dataIndex: 'finalidade',
            render: (f: FinalidadeImovel) => (
              <Tag color={f === 'venda' ? 'green' : f === 'ambas' ? 'gold' : 'blue'}>
                {f === 'venda' ? 'Venda' : f === 'ambas' ? 'Locação e venda' : 'Locação'}
              </Tag>
            ),
          },
          { title: 'Quartos', dataIndex: 'quartos' },
          { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
          { title: 'Venda', dataIndex: 'valorVenda', render: (v: number | null) => (v ? brl(v) : '—') },
          { title: 'Condomínio', dataIndex: 'valorCondominio', render: brl },
          ...(podeEditar
            ? [{ title: 'Ações', render: (_: unknown, r: ImovelResumo) => <Space onClick={(e) => e.stopPropagation()}><a onClick={() => abrirForm(r)}>editar</a></Space> }]
            : []),
        ]}
      />

      <Drawer
        title={editando ? `Editar — ${editando.codigo}` : 'Novo imóvel'}
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        width={560}
        destroyOnClose
      >
        <Form form={form} layout="vertical" onFinish={(v) => salvar.mutate(v as ImovelInput)}>
          <Row gutter={12}>
            <Col span={10}>
              <Form.Item name="tipoImovel" label="Tipo" initialValue="apartamento" rules={[{ required: true }]}>
                <Select options={Object.entries(TIPO_IMOVEL).map(([v, l]) => ({ value: v, label: l }))} />
              </Form.Item>
            </Col>
            <Col span={14}>
              <Form.Item name="proprietarioId" label="Proprietário" rules={[{ required: true, message: 'Obrigatório' }]}>
                <Select
                  showSearch
                  optionFilterProp="label"
                  options={(proprietarios?.items ?? []).map((p) => ({ value: p.id, label: p.nome }))}
                />
              </Form.Item>
            </Col>
          </Row>
          <Form.Item name="logradouro" label="Logradouro" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Row gutter={12}>
            <Col span={6}><Form.Item name="numero" label="Número" rules={[{ required: true }]}><Input /></Form.Item></Col>
            <Col span={6}><Form.Item name="complemento" label="Complemento"><Input /></Form.Item></Col>
            <Col span={6}><Form.Item name="cep" label="CEP"><Input /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={10}><Form.Item name="bairro" label="Bairro" rules={[{ required: true }]}><Input /></Form.Item></Col>
            <Col span={10}><Form.Item name="cidade" label="Cidade" rules={[{ required: true }]}><Input /></Form.Item></Col>
            <Col span={4}><Form.Item name="uf" label="UF" rules={[{ required: true }]}><Input maxLength={2} style={{ textTransform: 'uppercase' }} /></Form.Item></Col>
          </Row>
          <Form.Item name="condominioNome" label="Nome do condomínio"><Input /></Form.Item>
          <Row gutter={12}>
            <Col span={6}><Form.Item name="quartos" label="Quartos" initialValue={0}><InputNumber min={0} style={{ width: '100%' }} /></Form.Item></Col>
            <Col span={6}><Form.Item name="banheiros" label="Banheiros" initialValue={1}><InputNumber min={0} style={{ width: '100%' }} /></Form.Item></Col>
            <Col span={6}><Form.Item name="vagas" label="Vagas" initialValue={0}><InputNumber min={0} style={{ width: '100%' }} /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={8}><Form.Item name="areaUtil" label="Área útil (m²)"><InputNumber min={0} style={{ width: '100%' }} /></Form.Item></Col>
            <Col span={8}><Form.Item name="areaTotal" label="Área total (m²)"><InputNumber min={0} style={{ width: '100%' }} /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={8}>
              <Form.Item name="finalidade" label="Finalidade" initialValue="locacao" rules={[{ required: true }]}>
                <Select
                  options={[
                    { value: 'locacao', label: 'Locação' },
                    { value: 'venda', label: 'Venda' },
                    { value: 'ambas', label: 'Locação e venda' },
                  ]}
                />
              </Form.Item>
            </Col>
          </Row>
          <Typography.Text type="secondary">Valores</Typography.Text>
          <Form.Item
            noStyle
            shouldUpdate={(prev, cur) => prev.finalidade !== cur.finalidade}
          >
            {({ getFieldValue }) => (
              <Row gutter={12}>
                {getFieldValue('finalidade') !== 'venda' && (
                  <Col span={8}>
                    <Form.Item
                      name="valorAluguel"
                      label="Aluguel"
                      rules={getFieldValue('finalidade') === 'locacao' ? [{ required: true, message: 'Obrigatório para locação' }] : []}
                    >
                      <InputNumber min={0.01} precision={2} prefix="R$" style={{ width: '100%' }} />
                    </Form.Item>
                  </Col>
                )}
                {getFieldValue('finalidade') !== 'locacao' && (
                  <Col span={8}>
                    <Form.Item
                      name="valorVenda"
                      label="Preço de venda"
                      rules={[{ required: true, message: 'Obrigatório para venda' }]}
                    >
                      <InputNumber min={0.01} precision={2} prefix="R$" style={{ width: '100%' }} />
                    </Form.Item>
                  </Col>
                )}
                <Col span={8}><Form.Item name="valorCondominio" label="Condomínio" initialValue={0}><InputNumber min={0} precision={2} prefix="R$" style={{ width: '100%' }} /></Form.Item></Col>
              </Row>
            )}
          </Form.Item>
          <Row gutter={12}>
            <Col span={8}><Form.Item name="valorIptu" label="IPTU" initialValue={0}><InputNumber min={0} precision={2} prefix="R$" style={{ width: '100%' }} /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={12}>
              <Form.Item name="taxaAdministracaoPercentual" label="Taxa de administração (%)" initialValue={10} rules={[{ required: true }]}>
                <InputNumber min={0} max={100} precision={2} style={{ width: '100%' }} />
              </Form.Item>
            </Col>
          </Row>
          <Form.Item name="descricao" label="Descrição"><Input.TextArea rows={3} /></Form.Item>
          <Form.Item name="observacoesInternas" label="Observações internas"><Input.TextArea rows={2} /></Form.Item>
          <Typography.Text type="secondary">Anúncio e publicação</Typography.Text>
          <Form.Item name="anuncioTitulo" label="Título do anúncio" extra="Usado nos portais e no site. Se vazio, usa um título automático.">
            <Input maxLength={150} placeholder="Ex.: Apartamento reformado com varanda gourmet" />
          </Form.Item>
          <Form.Item name="anuncioDescricao" label="Texto do anúncio" extra="Se vazio, reaproveita a descrição do imóvel.">
            <Input.TextArea rows={3} />
          </Form.Item>
          <Form.Item style={{ marginBottom: 0 }}>
            <Space size="large">
              <Form.Item name="publicarZapVivaReal" valuePropName="checked" initialValue={false} noStyle>
                <Checkbox>Zap / VivaReal</Checkbox>
              </Form.Item>
              <Form.Item name="publicarOlx" valuePropName="checked" initialValue={false} noStyle>
                <Checkbox>OLX</Checkbox>
              </Form.Item>
              <Form.Item name="publicarSite" valuePropName="checked" initialValue={false} noStyle>
                <Checkbox>Site (API pública)</Checkbox>
              </Form.Item>
            </Space>
          </Form.Item>
          <Typography.Text type="secondary" style={{ fontSize: 12 }}>
            Imóvel locado sai automaticamente dos feeds e da API pública (RF-PORT-01).
          </Typography.Text>
          <Space style={{ marginTop: 16 }}>
            <Button type="primary" htmlType="submit" loading={salvar.isPending}>Salvar</Button>
            <Button onClick={() => setDrawerAberto(false)}>Cancelar</Button>
          </Space>
        </Form>
      </Drawer>
    </Card>
  );
}

