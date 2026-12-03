import { Button, Card, Form, Input, Typography, App as AntApp } from 'antd';
import { LockOutlined, UserOutlined } from '@ant-design/icons';
import { useState } from 'react';
import { Navigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { apiError } from '../api/client';

export default function Login() {
  const { usuario, login } = useAuth();
  const { message } = AntApp.useApp();
  const [loading, setLoading] = useState(false);

  if (usuario) return <Navigate to="/" replace />;

  const onFinish = async (values: { email: string; senha: string }) => {
    setLoading(true);
    try {
      await login(values.email, values.senha);
    } catch (e) {
      message.error(apiError(e).title);
    } finally {
      setLoading(false);
    }
  };

  return (
    <div
      style={{
        minHeight: '100vh',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        background: '#0f172a',
      }}
    >
      <Card style={{ width: 'min(380px, calc(100vw - 32px))', boxShadow: '0 8px 24px rgba(0,0,0,.35)' }}>
        <div style={{ textAlign: 'center', marginBottom: 24 }}>
          <Typography.Title level={3} style={{ margin: 0 }}>
            IMOBI<span style={{ color: '#1d4ed8' }}>MANAGER</span>
          </Typography.Title>
          <Typography.Text type="secondary">Gestão de locação e venda imobiliária</Typography.Text>
        </div>
        <Form layout="vertical" onFinish={onFinish}>
          <Form.Item name="email" rules={[{ required: true, message: 'Informe o e-mail' }]}>
            <Input prefix={<UserOutlined />} placeholder="E-mail" size="large" autoFocus inputMode="email" autoComplete="username" />
          </Form.Item>
          <Form.Item name="senha" rules={[{ required: true, message: 'Informe a senha' }]}>
            <Input.Password prefix={<LockOutlined />} placeholder="Senha" size="large" autoComplete="current-password" />
          </Form.Item>
          <Button type="primary" htmlType="submit" block size="large" loading={loading}>
            Entrar
          </Button>
        </Form>
        <Typography.Paragraph type="secondary" style={{ marginTop: 16, marginBottom: 0, fontSize: 12 }}>
          Acesso restrito. Credenciais iniciais definidas nas variáveis <code>Seed__*</code> do ambiente.
        </Typography.Paragraph>
      </Card>
    </div>
  );
}
