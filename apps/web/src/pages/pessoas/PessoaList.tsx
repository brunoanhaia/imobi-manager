import { useState } from 'react';
import { App as AntApp, Button, Card, Checkbox, Col, Drawer, Form, Input, Row, Select, Space, Tag, Typography } from 'antd';
import { PlusOutlined } from '@ant-design/icons';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { PessoasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { PessoaInput, PessoaResumo } from '../../api/types';
import { papeisLabel, TIPO_PESSOA } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';

const PAPEL_OPTIONS = [
  { value: 'proprietario', label: 'Proprietário' },
  { value: 'locatario', label: 'Locatário' },
  { value: 'fiador', label: 'Fiador' },
  { value: 'corretor', label: 'Corretor' },
];

export default function PessoaList() {
  const { hasRole } = useAuth();
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [papel, setPapel] = useState<string | undefined>();
  const [pagina, setPagina] = useState(1);
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<PessoaResumo | null>(null);
  const [form] = Form.useForm<PessoaInput & { papeisList: string[] }>();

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
    mutationFn: (values: PessoaInput & { papeisList: string[] }) => {
      const { papeisList, ...resto } = values;
      const payload: PessoaInput = { ...resto, papeis: papeisList.join(', ') };
      return editando ? PessoasApi.atualizar(editando.id, payload) : PessoasApi.criar(payload);
    },
    onSuccess: () => {
      message.success('Pessoa salva com sucesso.');
      qc.invalidateQueries({ queryKey: ['pessoas'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      setDrawerAberto(false);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const abrirForm = async (pessoa: PessoaResumo | null) => {
    setEditando(pessoa);
    form.resetFields();
    if (pessoa) {
      const detalhe = await PessoasApi.obter(pessoa.id);
      form.setFieldsValue({
        ...detalhe,
        papeisList: detalhe.papeis.split(',').map((p) => p.trim()),
      } as never);
    }
    setDrawerAberto(true);
  };

  const podeEditar = hasRole('Admin', 'Corretor');

  return (
    <Card
      title="Pessoas"
      extra={
        podeEditar && (
          <Button type="primary" icon={<PlusOutlined />} onClick={() => abrirForm(null)}>
            Nova pessoa
          </Button>
        )
      }
    >
      <Space className="filtros-responsivos" style={{ marginBottom: 16 }} wrap>
        <Input.Search
          placeholder="Nome, documento ou e-mail"
          allowClear
          style={{ width: 280 }}
          onSearch={(v) => { setPagina(1); setSearch(v); }}
        />
        <Select
          placeholder="Papel"
          allowClear
          style={{ width: 160 }}
          value={papel}
          onChange={(v) => { setPagina(1); setPapel(v); }}
          options={[{ value: 'todos', label: 'Todos' }, ...PAPEL_OPTIONS]}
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
          showTotal: (t) => `${t} pessoa(s)`,
        }}
        onRowClick={(r) => navigate(`/pessoas/${r.id}`)}
        tituloCartao={(r) => (
          <Space size={6} wrap>
            <Link to={`/pessoas/${r.id}`} onClick={(e) => e.stopPropagation()}>{r.nome}</Link>
            <Tag color={r.ativo ? 'default' : 'red'}>{r.ativo ? 'Ativo' : 'Inativo'}</Tag>
          </Space>
        )}
        colunas={[
          { title: 'Nome', dataIndex: 'nome', render: (n, r) => <Link to={`/pessoas/${r.id}`}>{n}</Link> },
          { title: 'Tipo', dataIndex: 'tipoPessoa', render: (t: keyof typeof TIPO_PESSOA) => TIPO_PESSOA[t] },
          { title: 'Documento', dataIndex: 'cpfCnpj' },
          { title: 'Telefone', dataIndex: 'telefone' },
          { title: 'Papéis', dataIndex: 'papeis', render: papeisLabel },
          {
            title: 'Docs', dataIndex: 'id',
            render: (_, r) => (
              <Space>
                <Tag color={r.ativo ? 'default' : 'red'}>{r.ativo ? 'OK' : 'Inativo'}</Tag>
              </Space>
            ),
          },
          ...(podeEditar
            ? [
                {
                  title: 'Ações',
                  render: (_: unknown, r: PessoaResumo) => (
                    <Space onClick={(e) => e.stopPropagation()}>
                      <a onClick={() => abrirForm(r)}>Editar</a>
                    </Space>
                  ),
                },
              ]
            : []),
        ]}
      />

      <Drawer
        title={editando ? `Editar — ${editando.nome}` : 'Nova pessoa'}
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        width={520}
        destroyOnClose
      >
        <Form form={form} layout="vertical" onFinish={(v) => salvar.mutate(v)}>
          <Form.Item name="nome" label="Nome / Razão social" rules={[{ required: true, message: 'Obrigatório' }]}>
            <Input />
          </Form.Item>
          <Row gutter={12}>
            <Col span={12}>
              <Form.Item name="tipoPessoa" label="Tipo" initialValue="fisica" rules={[{ required: true }]}>
                <Select options={Object.entries(TIPO_PESSOA).map(([v, l]) => ({ value: v, label: l }))} />
              </Form.Item>
            </Col>
            <Col span={12}>
              <Form.Item name="cpfCnpj" label="CPF / CNPJ">
                <Input placeholder="Somente números" />
              </Form.Item>
            </Col>
          </Row>
          <Form.Item name="papeisList" label="Papéis" rules={[{ required: true, message: 'Informe ao menos um papel' }]}>
            <Checkbox.Group options={PAPEL_OPTIONS} />
          </Form.Item>
          <Row gutter={12}>
            <Col span={12}><Form.Item name="email" label="E-mail"><Input /></Form.Item></Col>
            <Col span={12}><Form.Item name="telefone" label="Telefone"><Input /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={12}><Form.Item name="rg" label="RG"><Input /></Form.Item></Col>
            <Col span={12}><Form.Item name="orgaoEmissor" label="Órgão emissor"><Input /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={12}><Form.Item name="nacionalidade" label="Nacionalidade"><Input /></Form.Item></Col>
            <Col span={12}><Form.Item name="estadoCivil" label="Estado civil"><Input /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={12}><Form.Item name="profissao" label="Profissão"><Input /></Form.Item></Col>
          </Row>
          <Typography.Text type="secondary">Endereço</Typography.Text>
          <Form.Item name="enderecoLogradouro" label="Logradouro"><Input /></Form.Item>
          <Row gutter={12}>
            <Col span={8}><Form.Item name="enderecoNumero" label="Número"><Input /></Form.Item></Col>
            <Col span={8}><Form.Item name="enderecoComplemento" label="Complemento"><Input /></Form.Item></Col>
            <Col span={8}><Form.Item name="enderecoCep" label="CEP"><Input /></Form.Item></Col>
          </Row>
          <Row gutter={12}>
            <Col span={10}><Form.Item name="enderecoBairro" label="Bairro"><Input /></Form.Item></Col>
            <Col span={10}><Form.Item name="enderecoCidade" label="Cidade"><Input /></Form.Item></Col>
            <Col span={4}><Form.Item name="enderecoUf" label="UF"><Input maxLength={2} /></Form.Item></Col>
          </Row>
          <Form.Item name="observacoes" label="Observações"><Input.TextArea rows={2} /></Form.Item>
          <Space>
            <Button type="primary" htmlType="submit" loading={salvar.isPending}>Salvar</Button>
            <Button onClick={() => setDrawerAberto(false)}>Cancelar</Button>
          </Space>
        </Form>
      </Drawer>
    </Card>
  );
}
