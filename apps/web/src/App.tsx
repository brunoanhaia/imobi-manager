import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import AppLayout from './components/AppLayout';
import Login from './pages/Login';
import Dashboard from './pages/Dashboard';
import PessoaList from './pages/pessoas/PessoaList';
import PessoaDetail from './pages/pessoas/PessoaDetail';
import ImovelList from './pages/imoveis/ImovelList';
import ImovelDetail from './pages/imoveis/ImovelDetail';
import ContratoList from './pages/contratos/ContratoList';
import ContratoWizard from './pages/contratos/ContratoWizard';
import ContratoDetail from './pages/contratos/ContratoDetail';
import FinanceiroList from './pages/financeiro/FinanceiroList';
import ClausulaList from './pages/clausulas/ClausulaList';
import UsuarioList from './pages/usuarios/UsuarioList';
import LeadList from './pages/leads/LeadList';

function RequireAuth({ children }: { children: React.ReactElement }) {
  const { usuario } = useAuth();
  if (!usuario) return <Navigate to="/login" replace />;
  return children;
}

function RequireAdmin({ children }: { children: React.ReactElement }) {
  const { hasRole } = useAuth();
  if (!hasRole('Admin')) return <Navigate to="/" replace />;
  return children;
}

function RequireCorretagem({ children }: { children: React.ReactElement }) {
  const { hasRole } = useAuth();
  if (!hasRole('Admin', 'Corretor')) return <Navigate to="/" replace />;
  return children;
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<Login />} />
      <Route
        element={
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        }
      >
        <Route index element={<Dashboard />} />
        <Route path="pessoas" element={<PessoaList />} />
        <Route path="pessoas/:id" element={<PessoaDetail />} />
        <Route path="imoveis" element={<ImovelList />} />
        <Route path="imoveis/:id" element={<ImovelDetail />} />
        <Route path="contratos" element={<ContratoList />} />
        <Route path="contratos/novo" element={<ContratoWizard />} />
        <Route path="contratos/:id" element={<ContratoDetail />} />
        <Route path="financeiro" element={<FinanceiroList />} />
        <Route
          path="leads"
          element={
            <RequireCorretagem>
              <LeadList />
            </RequireCorretagem>
          }
        />
        <Route
          path="clausulas"
          element={
            <RequireAdmin>
              <ClausulaList />
            </RequireAdmin>
          }
        />
        <Route
          path="usuarios"
          element={
            <RequireAdmin>
              <UsuarioList />
            </RequireAdmin>
          }
        />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
