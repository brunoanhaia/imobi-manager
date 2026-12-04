import { useState } from 'react';
import {
  AppBar,
  Box,
  Chip,
  Divider,
  Drawer,
  IconButton,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
  Toolbar,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { Typography } from '../ui/layout';
import MenuIcon from '@mui/icons-material/Menu';
import LogoutIcon from '@mui/icons-material/Logout';
import DashboardIcon from '@mui/icons-material/DashboardOutlined';
import PeopleIcon from '@mui/icons-material/PeopleOutlined';
import ApartmentIcon from '@mui/icons-material/ApartmentOutlined';
import DescriptionIcon from '@mui/icons-material/DescriptionOutlined';
import BankIcon from '@mui/icons-material/AccountBalanceOutlined';
import BoltIcon from '@mui/icons-material/BoltOutlined';
import ArticleIcon from '@mui/icons-material/ArticleOutlined';
import PersonIcon from '@mui/icons-material/PersonOutlineOutlined';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { ROLE_LABEL } from '../utils/format';

const LARGURA_MENU = 240;

export default function AppLayout() {
  const { usuario, logout, hasRole } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const theme = useTheme();
  const celular = useMediaQuery(theme.breakpoints.down('lg'));
  const [menuAberto, setMenuAberto] = useState(false);

  const menus = [
    { key: '/', icone: <DashboardIcon />, label: 'Dashboard' },
    { key: '/pessoas', icone: <PeopleIcon />, label: 'Pessoas' },
    { key: '/imoveis', icone: <ApartmentIcon />, label: 'Imóveis' },
    { key: '/contratos', icone: <DescriptionIcon />, label: 'Contratos' },
    { key: '/financeiro', icone: <BankIcon />, label: 'Financeiro' },
    ...(hasRole('Admin', 'Corretor')
      ? [{ key: '/leads', icone: <BoltIcon />, label: 'Leads' }]
      : []),
    ...(hasRole('Admin')
      ? [
          { key: '/clausulas', icone: <ArticleIcon />, label: 'Cláusulas' },
          { key: '/usuarios', icone: <PersonIcon />, label: 'Usuários' },
        ]
      : []),
  ];

  const irPara = (key: string) => {
    navigate(key);
    setMenuAberto(false);
  };

  const marca = (
    <Box sx={{ px: 2.5, py: 2.5 }}>
      <Typography variant="h6" sx={{ letterSpacing: 0.4, fontWeight: 800, color: 'common.white' }}>
        IMOBI<Typography component="span" variant="h6" sx={{ color: '#60a5fa', fontWeight: 800 }}>MANAGER</Typography>
      </Typography>
    </Box>
  );

  const menu = (
    <List sx={{ px: 1 }}>
      {menus.map((item) => (
        <ListItemButton
          key={item.key}
          selected={location.pathname === item.key}
          onClick={() => irPara(item.key)}
          sx={{
            borderRadius: 2,
            mb: 0.5,
            color: 'rgba(255,255,255,.78)',
            '&.Mui-selected': { bgcolor: 'primary.main', color: '#fff' },
            '&.Mui-selected:hover': { bgcolor: 'primary.dark' },
            '&:hover': { bgcolor: 'rgba(255,255,255,.08)' },
          }}
        >
          <ListItemIcon sx={{ color: 'inherit', minWidth: 40 }}>{item.icone}</ListItemIcon>
          <ListItemText primary={<Typography sx={{ fontSize: 14, fontWeight: 500 }}>{item.label}</Typography>} />
        </ListItemButton>
      ))}
    </List>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <Drawer
        variant={celular ? 'temporary' : 'permanent'}
        open={celular ? menuAberto : true}
        onClose={() => setMenuAberto(false)}
        ModalProps={{ keepMounted: true }}
        sx={{
          width: LARGURA_MENU,
          flexShrink: 0,
          '& .MuiDrawer-paper': { width: LARGURA_MENU, boxSizing: 'border-box', bgcolor: '#0f172a' },
        }}
      >
        {marca}
        <Divider sx={{ borderColor: 'rgba(255,255,255,.12)', mb: 1 }} />
        {menu}
      </Drawer>

      <Box sx={{ flexGrow: 1, minWidth: 0, display: 'flex', flexDirection: 'column' }}>
        <AppBar position="sticky" color="inherit" elevation={0} sx={{ borderBottom: '1px solid', borderColor: 'divider' }}>
          <Toolbar sx={{ gap: 1, px: { xs: 1, sm: 2.5 } }}>
            {celular && (
              <IconButton edge="start" aria-label="Abrir menu" onClick={() => setMenuAberto(true)}>
                <MenuIcon />
              </IconButton>
            )}
            <Typography
              variant="subtitle1"
              fontWeight={800}
              noWrap
              sx={{ display: { xs: 'block', lg: 'none' }, letterSpacing: 0.3 }}
            >
              IMOBI<span style={{ color: '#1d4ed8' }}>MANAGER</span>
            </Typography>
            <Box sx={{ flexGrow: 1 }} />
            <Typography noWrap sx={{ display: { xs: 'none', sm: 'block' }, maxWidth: 220, fontWeight: 600 }}>
              {usuario?.nome}
            </Typography>
            {usuario && (
              <Chip
                size="small"
                label={ROLE_LABEL[usuario.role]}
                color={usuario.role === 'Admin' ? 'primary' : usuario.role === 'Financeiro' ? 'success' : 'info'}
                variant="outlined"
                sx={{ display: { xs: 'none', sm: 'inline-flex' } }}
              />
            )}
            <IconButton aria-label="Sair" title="Sair" onClick={logout} size="small">
              <LogoutIcon />
            </IconButton>
          </Toolbar>
        </AppBar>

        <Box component="main" sx={{ flexGrow: 1, p: { xs: 1.5, md: 3 }, bgcolor: 'background.default' }}>
          <Outlet />
        </Box>
      </Box>
    </Box>
  );
}
