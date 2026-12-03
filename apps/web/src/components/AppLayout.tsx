import { useState } from 'react';
import { Button, Drawer, Grid, Layout, Menu, Space, Tag, Typography } from 'antd';
import {
  ApartmentOutlined, BankOutlined, ContainerOutlined, DashboardOutlined,
  FileTextOutlined, LogoutOutlined, MenuOutlined, TeamOutlined, ThunderboltOutlined, UserOutlined,
} from '@ant-design/icons';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { ROLE_LABEL } from '../utils/format';

const { Sider, Header, Content } = Layout;

export default function AppLayout() {
  const { usuario, logout, hasRole } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const telas = Grid.useBreakpoint();
  const celular = !telas.lg;
  const [menuAberto, setMenuAberto] = useState(false);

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

  const irPara = (key: string) => {
    navigate(key);
    setMenuAberto(false);
  };

  const marca = (
    <div className="app-marca">
      IMOBI<span>MANAGER</span>
    </div>
  );

  const menu = (
    <Menu
      theme="dark"
      mode="inline"
      selectedKeys={[location.pathname]}
      items={menus}
      onClick={({ key }) => irPara(key)}
    />
  );

  return (
    <Layout style={{ minHeight: '100vh' }}>
      {!celular && (
        <Sider theme="dark" breakpoint="lg" collapsedWidth={0}>
          {marca}
          {menu}
        </Sider>
      )}

      {celular && (
        <Drawer
          placement="left"
          open={menuAberto}
          onClose={() => setMenuAberto(false)}
          width={260}
          closable={false}
          styles={{ body: { padding: 0, background: '#001529' } }}
        >
          {marca}
          {menu}
        </Drawer>
      )}

      <Layout>
        <Header className="app-header">
          <div className="app-header-esquerda">
            {celular && (
              <Button
                type="text"
                icon={<MenuOutlined />}
                aria-label="Abrir menu"
                onClick={() => setMenuAberto(true)}
                className="app-menu-botao"
              />
            )}
            {celular && (
              <Typography.Text strong className="app-header-marca">
                IMOBI<span>MANAGER</span>
              </Typography.Text>
            )}
          </div>

          <Space size={8} className="app-header-usuario">
            <Typography.Text strong ellipsis className="app-header-nome">
              {usuario?.nome}
            </Typography.Text>
            {usuario && (
              <Tag color={usuario.role === 'Admin' ? 'geekblue' : usuario.role === 'Financeiro' ? 'green' : 'blue'}>
                {ROLE_LABEL[usuario.role]}
              </Tag>
            )}
            <Button type="text" icon={<LogoutOutlined />} onClick={logout} aria-label="Sair" title="Sair" />
          </Space>
        </Header>

        <Content className="app-content">
          <Outlet />
        </Content>
      </Layout>
    </Layout>
  );
}
