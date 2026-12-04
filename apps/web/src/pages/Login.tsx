import { useState } from 'react';
import {
  Box,
  Button,
  Card,
  CardContent,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../ui/layout';
import { Navigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { apiError } from '../api/client';
import { useToast } from '../ui/Toast';

export default function Login() {
  const { usuario, login } = useAuth();
  const toast = useToast();
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [loading, setLoading] = useState(false);

  if (usuario) return <Navigate to="/" replace />;

  const onFinish = async (e: React.FormEvent) => {
    e.preventDefault();
    setLoading(true);
    try {
      await login(email, senha);
    } catch (err) {
      toast.error(apiError(err).title);
    } finally {
      setLoading(false);
    }
  };

  return (
    <Box
      sx={{
        minHeight: '100vh',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        bgcolor: '#0f172a',
        p: 2,
      }}
    >
      <Card sx={{ width: '100%', maxWidth: 400, boxShadow: '0 8px 32px rgba(0,0,0,.35)' }}>
        <CardContent sx={{ p: { xs: 3, sm: 4 } }}>
          <Box sx={{ textAlign: 'center', mb: 3 }}>
            <Typography variant="h5" fontWeight={800}>
              IMOBI<span style={{ color: '#1d4ed8' }}>MANAGER</span>
            </Typography>
            <Typography variant="body2" color="text.secondary">
              Gestão de locação e venda imobiliária
            </Typography>
          </Box>

          <Stack component="form" spacing={2} onSubmit={onFinish}>
            <TextField
              label="E-mail"
              type="email"
              autoComplete="username"
              autoFocus
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
            <TextField
              label="Senha"
              type="password"
              autoComplete="current-password"
              value={senha}
              onChange={(e) => setSenha(e.target.value)}
              required
            />
            <Button type="submit" variant="contained" size="large" disabled={loading}>
              {loading ? 'Entrando…' : 'Entrar'}
            </Button>
          </Stack>

          <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 2 }}>
            Acesso restrito. Credenciais iniciais definidas nas variáveis <code>Seed__*</code> do ambiente.
          </Typography>
        </CardContent>
      </Card>
    </Box>
  );
}
