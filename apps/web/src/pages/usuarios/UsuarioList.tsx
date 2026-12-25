import { useState } from 'react';
import {
  Box,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  Drawer,
  FormControlLabel,
  Switch,
  TextField,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import AddIcon from '@mui/icons-material/Add';
import { Controller, useForm } from 'react-hook-form';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { UsuariosApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Usuario } from '../../api/types';
import { ROLE_LABEL, dtHora } from '../../utils/format';
import TabelaResponsiva from '../../components/TabelaResponsiva';
import PageCard from '../../ui/PageCard';
import { useToast } from '../../ui/Toast';
import { CampoSelect, CampoTexto } from '../../ui/fields';

const ROLES = ['Admin', 'Corretor', 'Financeiro'] as const;

interface FormValues {
  nome: string;
  email: string;
  senha?: string;
  role: string;
  ativo: boolean;
}

export default function UsuarioList() {
  const toast = useToast();
  const qc = useQueryClient();
  const [drawerAberto, setDrawerAberto] = useState(false);
  const [editando, setEditando] = useState<Usuario | null>(null);
  const [senhaModal, setSenhaModal] = useState<Usuario | null>(null);
  const { control, handleSubmit, reset } = useForm<FormValues>({
    defaultValues: { nome: '', email: '', senha: '', role: 'Corretor', ativo: true },
  });
  const senhaForm = useForm<{ novaSenha: string }>({ defaultValues: { novaSenha: '' } });

  const { data, isLoading } = useQuery({ queryKey: ['usuarios'], queryFn: UsuariosApi.listar });

  const salvar = useMutation({
    mutationFn: (values: FormValues) =>
      editando
        ? UsuariosApi.atualizar(editando.id, { nome: values.nome, role: values.role, ativo: values.ativo })
        : UsuariosApi.criar({ nome: values.nome, email: values.email, senha: values.senha!, role: values.role }),
    onSuccess: () => {
      toast.success('Usuário salvo.');
      qc.invalidateQueries({ queryKey: ['usuarios'] });
      setDrawerAberto(false);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const trocarSenha = useMutation({
    mutationFn: (v: { novaSenha: string }) => UsuariosApi.trocarSenha(senhaModal!.id, v.novaSenha),
    onSuccess: () => {
      toast.success('Senha alterada.');
      setSenhaModal(null);
    },
    onError: (e) => toast.error(apiError(e).title),
  });

  const abrirForm = (u: Usuario | null) => {
    setEditando(u);
    reset(u
      ? { nome: u.nome, email: u.email, role: u.role, ativo: u.ativo, senha: '' }
      : { nome: '', email: '', senha: '', role: 'Corretor', ativo: true });
    setDrawerAberto(true);
  };

  return (
    <PageCard
      titulo="Usuários do sistema"
      extra={
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => abrirForm(null)}>
          Novo usuário
        </Button>
      }
    >
      <TabelaResponsiva
        rowKey="id"
        carregando={isLoading}
        dados={data ?? []}
        tituloCartao={(u) => (
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
            <span>{u.nome}</span>
            <Chip
              size="small"
              label={ROLE_LABEL[u.role]}
              color={u.role === 'Admin' ? 'primary' : u.role === 'Financeiro' ? 'success' : 'info'}
            />
          </Stack>
        )}
        colunas={[
          { title: 'Nome', dataIndex: 'nome' },
          { title: 'E-mail', dataIndex: 'email' },
          {
            title: 'Perfil', dataIndex: 'role',
            render: (r: string) => (
              <Chip
                size="small"
                label={ROLE_LABEL[r]}
                color={r === 'Admin' ? 'primary' : r === 'Financeiro' ? 'success' : 'info'}
              />
            ),
          },
          { title: 'Ativo', dataIndex: 'ativo', render: (a: boolean) => (a ? <Chip size="small" label="sim" color="success" /> : <Chip size="small" label="não" color="error" />) },
          { title: 'Criado em', dataIndex: 'criadoEm', render: dtHora },
          {
            title: 'Ações',
            render: (_: unknown, u: Usuario) => (
              <Stack direction="row" spacing={1}>
                <Button size="small" onClick={() => abrirForm(u)}>editar</Button>
                <Button size="small" onClick={() => { senhaForm.reset({ novaSenha: '' }); setSenhaModal(u); }}>
                  alterar senha
                </Button>
              </Stack>
            ),
          },
        ]}
      />

      <Drawer
        anchor="right"
        open={drawerAberto}
        onClose={() => setDrawerAberto(false)}
        slotProps={{ paper: { sx: { width: { xs: '100%', sm: 440 } } } }}
      >
        <Box sx={{ p: { xs: 2, sm: 3 } }}>
          <Typography variant="h6">{editando ? `Editar — ${editando.nome}` : 'Novo usuário'}</Typography>
          <Divider sx={{ my: 2 }} />
          <Stack component="form" spacing={2} onSubmit={handleSubmit((v) => salvar.mutate(v))}>
            <CampoTexto control={control} name="nome" label="Nome" rules={{ required: 'Obrigatório' }} />
            <CampoTexto
              control={control}
              name="email"
              label="E-mail"
              type="email"
              autoComplete="email"
              disabled={!!editando}
              rules={{
                required: 'Informe um e-mail válido',
                pattern: { value: /^\S+@\S+\.\S+$/, message: 'Informe um e-mail válido' },
              }}
            />
            {!editando && (
              <CampoTexto
                control={control}
                name="senha"
                label="Senha"
                type="password"
                rules={{ required: 'Obrigatório', minLength: { value: 12, message: 'Mínimo de 12 caracteres' } }}
              />
            )}
            <CampoSelect
              control={control}
              name="role"
              label="Perfil"
              rules={{ required: 'Obrigatório' }}
              options={ROLES.map((r) => ({ value: r, label: ROLE_LABEL[r] }))}
            />
            <Controller
              control={control}
              name="ativo"
              render={({ field }) => (
                <FormControlLabel
                  control={<Switch checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />}
                  label="Ativo"
                />
              )}
            />
            <Stack direction="row" spacing={1}>
              <Button type="submit" variant="contained" disabled={salvar.isPending}>
                {salvar.isPending ? 'Salvando…' : 'Salvar'}
              </Button>
              <Button onClick={() => setDrawerAberto(false)}>Cancelar</Button>
            </Stack>
          </Stack>
        </Box>
      </Drawer>

      <Dialog open={!!senhaModal} onClose={() => setSenhaModal(null)} maxWidth="xs" fullWidth>
        <DialogTitle>Alterar senha — {senhaModal?.nome}</DialogTitle>
        <DialogContent>
          <Box component="form" onSubmit={senhaForm.handleSubmit((v) => trocarSenha.mutate(v))} sx={{ mt: 1 }}>
            <TextField
              label="Nova senha"
              type="password"
              autoComplete="new-password"
              error={!!senhaForm.formState.errors.novaSenha}
              helperText={senhaForm.formState.errors.novaSenha?.message}
              {...senhaForm.register('novaSenha', {
                required: 'Obrigatório',
                minLength: { value: 12, message: 'Mínimo de 12 caracteres' },
              })}
            />
          </Box>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setSenhaModal(null)}>Cancelar</Button>
          <Button variant="contained" disabled={trocarSenha.isPending} onClick={() => senhaForm.handleSubmit((v) => trocarSenha.mutate(v))()}>
            Alterar
          </Button>
        </DialogActions>
      </Dialog>
    </PageCard>
  );
}
