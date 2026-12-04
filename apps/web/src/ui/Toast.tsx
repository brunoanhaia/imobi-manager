import { createContext, useCallback, useContext, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { Alert, Snackbar } from '@mui/material';
import type { AlertColor } from '@mui/material';

interface Toast {
  id: number;
  mensagem: string;
  severidade: AlertColor;
}

interface ToastApi {
  success: (mensagem: string) => void;
  error: (mensagem: string) => void;
  warning: (mensagem: string) => void;
  info: (mensagem: string) => void;
}

const ToastContext = createContext<ToastApi | null>(null);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [atual, setAtual] = useState<Toast | null>(null);

  const enfileirar = useCallback((mensagem: string, severidade: AlertColor) => {
    setAtual({ id: Date.now() + Math.random(), mensagem, severidade });
  }, []);

  const api = useMemo<ToastApi>(
    () => ({
      success: (mensagem) => enfileirar(mensagem, 'success'),
      error: (mensagem) => enfileirar(mensagem, 'error'),
      warning: (mensagem) => enfileirar(mensagem, 'warning'),
      info: (mensagem) => enfileirar(mensagem, 'info'),
    }),
    [enfileirar],
  );

  return (
    <ToastContext.Provider value={api}>
      {children}
      <Snackbar
        key={atual?.id}
        open={!!atual}
        autoHideDuration={4500}
        onClose={() => setAtual(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        {atual ? (
          <Alert severity={atual.severidade} variant="filled" onClose={() => setAtual(null)} sx={{ width: '100%' }}>
            {atual.mensagem}
          </Alert>
        ) : undefined}
      </Snackbar>
    </ToastContext.Provider>
  );
}

export function useToast(): ToastApi {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error('useToast precisa estar dentro de ToastProvider');
  return ctx;
}
