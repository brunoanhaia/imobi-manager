import { Layout, Menu, Tag, Typography } from 'antd';
import {
  ApartmentOutlined, BankOutlined, ContainerOutlined, DashboardOutlined,
  FileTextOutlined, LogoutOutlined, TeamOutlined, ThunderboltOutlined, UserOutlined,
} from '@ant-design/icons';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { ROLE_LABEL } from '../utils/format';

const { Sider, Header, Content } = Layout;

export default function AppLayout() {
  const { usuario, logout, hasRole } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const menus = [
    { key: '/', icon: <DashboardOutlined />, label: 'Dashboard' },
    { key: '/pessoas', icon: <TeamOutlined />, label: 'Pessoas' },
    { key: '/imoveis', icon: <ApartmentOutlined />, label: 'Imóveis' },
    { key: '/contratos', icon: <FileTextOutlined />, label: 'Contratos' },
    { key: '/financeiro', icon: <BankOutlined />, label: 'Financeiro' },
    ...(hasRole('Admin', 'Corretor')
      ? [{ key: '/leads', icon: <ThunderboltOutlined />, label: 'Leads' }]
      : []),
    ...(hasRole('Admin')
      ? [
          { key: '/clausulas', icon: <ContainerOutlined />, label: 'Cláusulas' },
          { key: '/usuarios', icon: <UserOutlined />, label: 'Usuários' },
        ]
      : []),
  ];

  return (
    <Layout style={{ minHeight: '100vh' }}>
      <Sider theme="dark" breakpoint="lg" collapsedWidth={0}>
        <div style={{ color: '#fff', padding: 20, fontWeight: 700, fontSize: 16, letterSpacing: 0.5 }}>
          IMOBI<span style={{ color: '#60a5fa' }}>MANAGER</span>
        </div>
        <Menu
          theme="dark"
          mode="inline"
          selectedKeys={[location.pathname]}
          items={menus}
          onClick={({ key }) => navigate(key)}
        />
      </Sider>
      <Layout>
        <Header
          style={{
            background: '#fff',
            display: 'flex',
            justifyContent: 'flex-end',
            alignItems: 'center',
            gap: 12,
            paddingInline: 24,
            borderBottom: '1px solid #f0f0f0',
          }}
        >
          <Typography.Text strong>{usuario?.nome}</Typography.Text>
          {usuario && <Tag color={usuario.role === 'Admin' ? 'geekblue' : usuario.role === 'Financeiro' ? 'green' : 'blue'}>{ROLE_LABEL[usuario.role]}</Tag>}
          <LogoutOutlined onClick={logout} style={{ cursor: 'pointer', fontSize: 16 }} title="Sair" />
        </Header>
        <Content style={{ padding: 24, background: '#f5f5f5' }}>
          <Outlet />
        </Content>
      </Layout>
    </Layout>
  );
}
