import { useState } from 'react';
import { App as AntApp, Button, Card, Drawer, Form, Input, InputNumber, Popconfirm, Space, Switch, Tag, Typography } from 'antd';
import { PlusOutlined } from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ClausulasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Clausula, ClausulaInput } from '../../api/types';
import { dtHora } from '../../utils/format';
import TabelaResponsiva from '../../components/TabelaResponsiva';

export default function ClausulaList() {
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<Clausula | null>(null);
  const [form] = Form.useForm<ClausulaInput>();

  const { data, isLoading } = useQuery({ queryKey: ['clausulas'], queryFn: () => ClausulasApi.listar() });

  const salvar = useMutation({
    mutationFn: (values: ClausulaInput) =>
      editando ? ClausulasApi.atualizar(editando.id, values) : ClausulasApi.criar(values),
    onSuccess: (c) => {
      message.success(`Cláusula salva (versão ${c.versao}).`);
      qc.invalidateQueries({ queryKey: ['clausulas'] });
      setDrawerAberto(false);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const alternarAtiva = useMutation({
    mutationFn: (c: Clausula) => ClausulasApi.atualizar(c.id, { titulo: c.titulo, texto: c.texto, ordem: c.ordem, ativa: !c.ativa }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['clausulas'] }),
    onError: (e) => message.error(apiError(e).title),
  });

  const abrirForm = (c: Clausula | null) => {
    setEditando(c);
    form.resetFields();
    if (c) form.setFieldsValue(c);
    setDrawerAberto(true);
  };

  return (
    <Card
      title="Biblioteca de cláusulas"
      extra={
        <Button type="primary" icon={<PlusOutlined />} onClick={() => abrirForm(null)}>
          Nova cláusula
        </Button>
      }
    >
      <Typography.Paragraph type="secondary">
        Cláusulas versionadas — o texto consolidado no contrato gerado nunca é alterado retroativamente.
      </Typography.Paragraph>
      <TabelaResponsiva
        rowKey="id"
        carregando={isLoading}
        dados={data ?? []}
        tituloCartao={(c) => (
          <Space size={6} wrap>
            <Tag>{c.ordem}</Tag>
            <span>{c.titulo}</span>
            <Tag>v{c.versao}</Tag>
          </Space>
        )}
        colunas={[
          { title: 'Ordem', dataIndex: 'ordem', width: 70 },
          { title: 'Título', dataIndex: 'titulo' },
          { title: 'Texto', dataIndex: 'texto', render: (t: string) => <Typography.Paragraph ellipsis={{ rows: 2 }} style={{ margin: 0, maxWidth: 480 }}>{t}</Typography.Paragraph> },
          { title: 'Versão', dataIndex: 'versao', render: (v: number) => <Tag>v{v}</Tag> },
          { title: 'Ativa', dataIndex: 'ativa', render: (_: unknown, c: Clausula) => (
            <Popconfirm
              title={c.ativa ? 'Desativar esta cláusula (não aparece no wizard)?' : 'Reativar esta cláusula?'}
              onConfirm={() => alternarAtiva.mutate(c)}
            >
              <Switch checked={c.ativa} />
            </Popconfirm>
          ) },
          { title: 'Atualizada', dataIndex: 'atualizadoEm', render: dtHora },
          {
            title: 'Ações',
            render: (_: unknown, c: Clausula) => <a onClick={() => abrirForm(c)}>editar</a>,
          },
        ]}
      />

      <Drawer
        title={editando ? `Editar — ${editando.titulo}` : 'Nova cláusula'}
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        width={520}
        destroyOnClose
      >
        <Form form={form} layout="vertical" onFinish={(v) => salvar.mutate(v)}>
          <Form.Item name="titulo" label="Título" rules={[{ required: true, message: 'Obrigatório' }]}>
            <Input placeholder="Ex.: Da conservação do imóvel" />
          </Form.Item>
          <Form.Item name="ordem" label="Ordem de exibição" initialValue={100} rules={[{ required: true }]}>
            <InputNumber min={0} style={{ width: '100%' }} />
          </Form.Item>
          <Form.Item name="texto" label="Texto" rules={[{ required: true, message: 'Obrigatório' }]}>
            <Input.TextArea rows={6} />
          </Form.Item>
          <Form.Item name="ativa" label="Ativa" valuePropName="checked" initialValue={true}>
            <Switch />
          </Form.Item>
          <Space>
            <Button type="primary" htmlType="submit" loading={salvar.isPending}>Salvar</Button>
            <Button onClick={() => setDrawerAberto(false)}>Cancelar</Button>
          </Space>
        </Form>
      </Drawer>
    </Card>
  );
}
