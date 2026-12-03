import { useState } from 'react';
import { App as AntApp, Button, Card, Drawer, Form, Input, Modal, Select, Space, Switch, Tag } from 'antd';
import { PlusOutlined } from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { UsuariosApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Usuario } from '../../api/types';
import { ROLE_LABEL, dtHora } from '../../utils/format';
import TabelaResponsiva from '../../components/TabelaResponsiva';

const ROLES = ['Admin', 'Corretor', 'Financeiro'] as const;

export default function UsuarioList() {
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<Usuario | null>(null);
  const [senhaModal, setSenhaModal] = useState<Usuario | null>(null);
  const [form] = Form.useForm();
  const [senhaForm] = Form.useForm();

  const { data, isLoading } = useQuery({ queryKey: ['usuarios'], queryFn: UsuariosApi.listar });

  const salvar = useMutation({
    mutationFn: (values: { nome: string; email: string; senha?: string; role: string; ativo: boolean }) =>
      editando
        ? UsuariosApi.atualizar(editando.id, { nome: values.nome, role: values.role, ativo: values.ativo })
        : UsuariosApi.criar({ nome: values.nome, email: values.email, senha: values.senha!, role: values.role }),
    onSuccess: () => {
      message.success('Usuário salvo.');
      qc.invalidateQueries({ queryKey: ['usuarios'] });
      setDrawerAberto(false);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const trocarSenha = useMutation({
    mutationFn: (v: { novaSenha: string }) => UsuariosApi.trocarSenha(senhaModal!.id, v.novaSenha),
    onSuccess: () => {
      message.success('Senha alterada.');
      setSenhaModal(null);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const abrirForm = (u: Usuario | null) => {
    setEditando(u);
    form.resetFields();
    if (u) form.setFieldsValue({ nome: u.nome, email: u.email, role: u.role, ativo: u.ativo });
    setDrawerAberto(true);
  };

  return (
    <Card
      title="Usuários do sistema"
      extra={
        <Button type="primary" icon={<PlusOutlined />} onClick={() => abrirForm(null)}>
          Novo usuário
        </Button>
      }
    >
      <TabelaResponsiva
        rowKey="id"
        carregando={isLoading}
        dados={data ?? []}
        tituloCartao={(u) => (
          <Space size={6} wrap>
            <span>{u.nome}</span>
            <Tag color={u.role === 'Admin' ? 'geekblue' : u.role === 'Financeiro' ? 'green' : 'blue'}>{ROLE_LABEL[u.role]}</Tag>
          </Space>
        )}
        colunas={[
          { title: 'Nome', dataIndex: 'nome' },
          { title: 'E-mail', dataIndex: 'email' },
          {
            title: 'Perfil', dataIndex: 'role',
            render: (r: string) => <Tag color={r === 'Admin' ? 'geekblue' : r === 'Financeiro' ? 'green' : 'blue'}>{ROLE_LABEL[r]}</Tag>,
          },
          { title: 'Ativo', dataIndex: 'ativo', render: (a: boolean) => (a ? <Tag color="green">sim</Tag> : <Tag color="red">não</Tag>) },
          { title: 'Criado em', dataIndex: 'criadoEm', render: dtHora },
          {
            title: 'Ações',
            render: (_: unknown, u: Usuario) => (
              <Space>
                <a onClick={() => abrirForm(u)}>editar</a>
                <a onClick={() => setSenhaModal(u)}>alterar senha</a>
              </Space>
            ),
          },
        ]}
      />

      <Drawer
        title={editando ? `Editar — ${editando.nome}` : 'Novo usuário'}
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        width={420}
        destroyOnClose
      >
        <Form form={form} layout="vertical" onFinish={(v) => salvar.mutate(v)}>
          <Form.Item name="nome" label="Nome" rules={[{ required: true, message: 'Obrigatório' }]}>
            <Input />
          </Form.Item>
          <Form.Item name="email" label="E-mail" rules={[{ required: true, type: 'email', message: 'Informe um e-mail válido' }]}>
            <Input disabled={!!editando} />
          </Form.Item>
          {!editando && (
            <Form.Item name="senha" label="Senha" rules={[{ required: true, message: 'Obrigatório' }, { min: 8, message: 'Mínimo de 8 caracteres' }]}>
              <Input.Password />
            </Form.Item>
          )}
          <Form.Item name="role" label="Perfil" rules={[{ required: true }]} initialValue="Corretor">
            <Select options={ROLES.map((r) => ({ value: r, label: ROLE_LABEL[r] }))} />
          </Form.Item>
          <Form.Item name="ativo" label="Ativo" valuePropName="checked" initialValue={true}>
            <Switch />
          </Form.Item>
          <Space>
            <Button type="primary" htmlType="submit" loading={salvar.isPending}>Salvar</Button>
            <Button onClick={() => setDrawerAberto(false)}>Cancelar</Button>
          </Space>
        </Form>
      </Drawer>

      <Modal
        open={!!senhaModal}
        title={`Alterar senha — ${senhaModal?.nome ?? ''}`}
        onCancel={() => setSenhaModal(null)}
        onOk={() => senhaForm.submit()}
        confirmLoading={trocarSenha.isPending}
        okText="Alterar"
      >
        <Form form={senhaForm} layout="vertical" onFinish={(v) => trocarSenha.mutate(v)}>
          <Form.Item name="novaSenha" label="Nova senha" rules={[{ required: true, message: 'Obrigatório' }, { min: 8, message: 'Mínimo de 8 caracteres' }]}>
            <Input.Password />
          </Form.Item>
        </Form>
      </Modal>
    </Card>
  );
}
