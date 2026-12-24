import { createContext, Fragment, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { AuthApi } from '../api/endpoints';
import { TOKEN_KEY, USER_KEY } from '../api/client';
import type { UsuarioLogado } from '../api/types';

interface AuthContextValue {
  usuario: UsuarioLogado | null;
  login: (email: string, senha: string) => Promise<void>;
  logout: () => void;
  hasRole: (...roles: UsuarioLogado['role'][]) => boolean;
}

const AuthContext = createContext<AuthContextValue>({} as AuthContextValue);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [usuario, setUsuario] = useState<UsuarioLogado | null>(null);
  const [validating, setValidating] = useState(() => !!localStorage.getItem(TOKEN_KEY));
  const usuarioRef = useRef<UsuarioLogado | null>(null);
  const validationSeqRef = useRef(0); // drops stale /auth/me responses from superseded validations

  const applySession = useCallback((next: UsuarioLogado | null) => {
    usuarioRef.current = next;
    setUsuario(next);
  }, []);

  const clearSession = useCallback(() => {
    validationSeqRef.current++;
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    queryClient.clear();
    applySession(null);
    setValidating(false);
  }, [applySession, queryClient]);

  // Confirms the stored session against the API (revocation, expiry, role change, deactivation).
  const validateSession = useCallback(async () => {
    const seq = ++validationSeqRef.current;
    try {
      const me = await AuthApi.me();
      if (seq !== validationSeqRef.current) return;
      const previous = usuarioRef.current;
      if (previous && previous.id !== me.id) void queryClient.resetQueries(); // another account took over this tab's storage
      const payload = JSON.stringify(me);
      if (localStorage.getItem(USER_KEY) !== payload) localStorage.setItem(USER_KEY, payload);
      applySession(me);
    } catch {
      if (seq !== validationSeqRef.current) return;
      // Fail closed: any /auth/me failure (401, 5xx or network error) clears the stored session.
      // Trade-off: a brief API outage signs users out when they refresh, but an unverified token is never kept.
      clearSession();
    } finally {
      if (seq === validationSeqRef.current) setValidating(false);
    }
  }, [applySession, clearSession, queryClient]);

  useEffect(() => {
    if (!localStorage.getItem(TOKEN_KEY)) return;
    void validateSession();
  }, [validateSession]);

  // Keeps tabs in sync: logout in one tab signs out the others; login revalidates.
  useEffect(() => {
    const onStorage = (event: StorageEvent) => {
      if (event.key !== null && event.key !== TOKEN_KEY && event.key !== USER_KEY) return;
      if (!localStorage.getItem(TOKEN_KEY)) {
        clearSession();
        return;
      }
      if (event.key === USER_KEY) {
        const current = usuarioRef.current ? JSON.stringify(usuarioRef.current) : null;
        if (event.newValue === current) return;
      }
      void validateSession();
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, [clearSession, validateSession]);

  const login = useCallback(async (email: string, senha: string) => {
    const result = await AuthApi.login(email, senha);
    validationSeqRef.current++; // invalidates any in-flight /auth/me from a previous session
    queryClient.clear(); // drops anything cached from a previous session in this tab
    localStorage.setItem(TOKEN_KEY, result.token);
    localStorage.setItem(USER_KEY, JSON.stringify(result.usuario));
    applySession(result.usuario);
    setValidating(false);
  }, [applySession, queryClient]);

  const logout = clearSession;

  const hasRole = useCallback(
    (...roles: UsuarioLogado['role'][]) => !!usuario && roles.includes(usuario.role),
    [usuario],
  );

  const value = useMemo(() => ({ usuario, login, logout, hasRole }), [usuario, login, logout, hasRole]);
  if (validating) return null; // avoids rendering protected routes before the stored token is confirmed
  // Remount the route tree when the signed-in identity changes, so an account handoff (e.g. another
  // tab signs in) cannot leave a form from the previous user mounted and submitting under the new token.
  return (
    <AuthContext.Provider value={value}>
      <Fragment key={usuario?.id ?? 'anon'}>{children}</Fragment>
    </AuthContext.Provider>
  );
}

export function useAuth() {
  return useContext(AuthContext);
}
