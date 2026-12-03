import { createContext, useCallback, useContext, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { AuthApi } from '../api/endpoints';
import type { UsuarioLogado } from '../api/types';

interface AuthContextValue {
  usuario: UsuarioLogado | null;
  login: (email: string, senha: string) => Promise<void>;
  logout: () => void;
  hasRole: (...roles: UsuarioLogado['role'][]) => boolean;
}

const AuthContext = createContext<AuthContextValue>({} as AuthContextValue);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [usuario, setUsuario] = useState<UsuarioLogado | null>(() => {
    const raw = localStorage.getItem('imobi_user');
    return raw ? (JSON.parse(raw) as UsuarioLogado) : null;
  });

  const login = useCallback(async (email: string, senha: string) => {
    const r = await AuthApi.login(email, senha);
    localStorage.setItem('imobi_token', r.token);
    localStorage.setItem('imobi_user', JSON.stringify(r.usuario));
    setUsuario(r.usuario);
  }, []);

  const logout = useCallback(() => {
    localStorage.removeItem('imobi_token');
    localStorage.removeItem('imobi_user');
    setUsuario(null);
  }, []);

  const hasRole = useCallback(
    (...roles: UsuarioLogado['role'][]) => !!usuario && roles.includes(usuario.role),
    [usuario],
  );

  const value = useMemo(() => ({ usuario, login, logout, hasRole }), [usuario, login, logout, hasRole]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  return useContext(AuthContext);
}
