import { createContext, Fragment, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import axios from 'axios';
import { useQueryClient } from '@tanstack/react-query';
import { Box, Button, Typography } from '@mui/material';
import { AuthApi } from '../api/endpoints';
import { TOKEN_KEY } from '../api/client';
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
  const [sessionUnreachable, setSessionUnreachable] = useState(false);
  const usuarioRef = useRef<UsuarioLogado | null>(null);
  const validationSeqRef = useRef(0); // drops stale /auth/me responses from superseded validations

  const applySession = useCallback((next: UsuarioLogado | null) => {
    usuarioRef.current = next;
    setUsuario(next);
  }, []);

  const clearSession = useCallback(() => {
    validationSeqRef.current++;
    localStorage.removeItem(TOKEN_KEY);
    queryClient.clear();
    applySession(null);
    setValidating(false);
    setSessionUnreachable(false);
  }, [applySession, queryClient]);

  // Confirms the stored session against the API (revocation, expiry, role change, deactivation).
  const validateSession = useCallback(async () => {
    const seq = ++validationSeqRef.current;
    setSessionUnreachable(false);
    try {
      const me = await AuthApi.me();
      if (seq !== validationSeqRef.current) return;
      const previous = usuarioRef.current;
      if (previous && previous.id !== me.id) void queryClient.resetQueries(); // another account took over this tab's storage
      applySession(me);
    } catch (error) {
      if (seq !== validationSeqRef.current) return;
      // Only an explicit 401 proves the session is dead. Transient failures keep the stored token
      // and render the retry state until the session can be verified.
      if (axios.isAxiosError(error) && error.response?.status === 401) clearSession();
      else setSessionUnreachable(true);
    } finally {
      if (seq === validationSeqRef.current) setValidating(false);
    }
  }, [applySession, clearSession, queryClient]);

  const retryValidation = useCallback(() => {
    setSessionUnreachable(false);
    setValidating(true);
    void validateSession();
  }, [validateSession]);

  useEffect(() => {
    if (!localStorage.getItem(TOKEN_KEY)) return;
    void validateSession();
  }, [validateSession]);

  // Keeps tabs in sync: logout in one tab signs out the others; login revalidates.
  useEffect(() => {
    const onStorage = (event: StorageEvent) => {
      if (event.key !== null && event.key !== TOKEN_KEY) return;
      if (!localStorage.getItem(TOKEN_KEY)) {
        clearSession();
        return;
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
    applySession(result.usuario);
    setSessionUnreachable(false);
    setValidating(false);
  }, [applySession, queryClient]);

  const logout = clearSession;

  const hasRole = useCallback(
    (...roles: UsuarioLogado['role'][]) => !!usuario && roles.includes(usuario.role),
    [usuario],
  );

  const value = useMemo(() => ({ usuario, login, logout, hasRole }), [usuario, login, logout, hasRole]);
  if (validating) {
    return (
      <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center' }}>
        <Typography>Carregando…</Typography>
      </Box>
    );
  }
  if (sessionUnreachable && !usuario) {
    return (
      <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center' }}>
        <Box sx={{ textAlign: 'center' }}>
          <Typography sx={{ mb: 2 }}>Não foi possível verificar sua sessão.</Typography>
          <Button variant="contained" onClick={retryValidation}>
            Tentar novamente
          </Button>
          <Button sx={{ ml: 1 }} onClick={clearSession}>
            Sair
          </Button>
        </Box>
      </Box>
    );
  }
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
