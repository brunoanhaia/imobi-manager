import {
  Box,
  Card,
  CardContent,
  Chip,
} from '@mui/material';
import { Typography } from '../ui/layout';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { DashboardApi } from '../api/endpoints';
import { brl, competencia, DOC_TIPO, dt, MENSALIDADE_STATUS, papeisLabel, statusColor } from '../utils/format';
import type { Dashboard as DashboardData, MensalidadeStatus } from '../api/types';
import TabelaResponsiva from '../components/TabelaResponsiva';
import PageCard from '../ui/PageCard';

function Indicador({ titulo, valor, cor }: { titulo: string; valor: string | number; cor?: string }) {
  return (
    <Card>
      <CardContent>
        <Typography variant="body2" color="text.secondary" sx={{ minHeight: 40 }}>{titulo}</Typography>
        <Typography variant="h5" fontWeight={700} sx={{ color: cor, wordBreak: 'break-word' }}>
          {valor}
        </Typography>
      </CardContent>
    </Card>
  );
}

export default function Dashboard() {
  const { data, isLoading } = useQuery<DashboardData>({ queryKey: ['dashboard'], queryFn: DashboardApi.montar });

  if (!data) {
    return <Card sx={{ minHeight: 300 }}><CardContent>{isLoading ? 'Carregando…' : 'Sem dados.'}</CardContent></Card>;
  }

  const indicadores = [
    { titulo: 'Imóveis disponíveis', valor: data.imoveisDisponiveis },
    { titulo: 'Imóveis locados', valor: data.imoveisLocados },
    { titulo: 'Contratos ativos', valor: data.contratosAtivos },
    { titulo: 'Leads novos', valor: data.leadsNovos, cor: data.leadsNovos > 0 ? 'warning.main' : undefined },
    { titulo: 'Receita prevista do mês', valor: brl(data.receitaMensalPrevista), cor: 'success.dark' },
    { titulo: 'A vencer (30 dias)', valor: `${data.mensalidadesAVencer} — ${brl(data.valorAVencer)}` },
    { titulo: 'Vencidas', valor: `${data.mensalidadesVencidas} — ${brl(data.valorVencido)}`, cor: 'error.main' },
    { titulo: 'Arrecadado no mês', valor: brl(data.arrecadadoMesAtual) },
  ];

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)', lg: 'repeat(4, 1fr)' }, gap: 2 }}>
        {indicadores.map((i) => <Indicador key={i.titulo} {...i} />)}
        <Card sx={{ gridColumn: { xs: 'span 1', md: 'span 2' } }}>
          <CardContent>
            <Typography variant="body2" color="text.secondary">Arrecadação (6 meses)</Typography>
            <Box sx={{ mt: 1 }}>
              {data.arrecadacaoUltimos6Meses.map((m) => (
                <Box key={m.competencia} sx={{ display: 'flex', justifyContent: 'space-between', fontSize: 13, py: 0.25 }}>
                  <span>{competencia(`${m.competencia}-01`)}</span>
                  <span>{brl(m.valorArrecadado)}</span>
                </Box>
              ))}
            </Box>
          </CardContent>
        </Card>
      </Box>

      <PageCard titulo="Próximas mensalidades">
        <TabelaResponsiva
          rowKey="mensalidadeId"
          dados={data.proximasMensalidades}
          vazio="Nada a vencer."
          tituloCartao={(m) => (
            <Box sx={{ display: 'flex', gap: 1, alignItems: 'center', flexWrap: 'wrap' }}>
              <span>{m.locatarioNome}</span>
              <Chip size="small" label={MENSALIDADE_STATUS[m.status]} color={statusColor(m.status)} />
            </Box>
          )}
          colunas={[
            { title: 'Locatário', dataIndex: 'locatarioNome' },
            { title: 'Imóvel', dataIndex: 'imovelEndereco' },
            { title: 'Vencimento', dataIndex: 'vencimento', render: dt },
            { title: 'Valor', dataIndex: 'valorTotal', render: brl },
            { title: 'Status', dataIndex: 'status', render: (s: MensalidadeStatus) => <Chip size="small" label={MENSALIDADE_STATUS[s]} color={statusColor(s)} /> },
          ]}
        />
      </PageCard>

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, gap: 3 }}>
        <PageCard titulo="Contratos expirando em 90 dias">
          <TabelaResponsiva
            rowKey="contratoId"
            dados={data.contratosAExpirar}
            vazio="Nenhum contrato expirando."
            tituloCartao={(c) => (
              <Box sx={{ display: 'flex', gap: 1, alignItems: 'center', flexWrap: 'wrap' }}>
                <Link to={`/contratos/${c.contratoId}`}>{c.numero}</Link>
                <Chip size="small" label={`${c.diasRestantes} dias`} color={c.diasRestantes <= 30 ? 'warning' : 'default'} />
              </Box>
            )}
            colunas={[
              { title: 'Contrato', dataIndex: 'numero', render: (n, r) => <Link to={`/contratos/${r.contratoId}`}>{n}</Link> },
              { title: 'Locatário', dataIndex: 'locatarioNome' },
              { title: 'Fim', dataIndex: 'dataFim', render: dt },
              { title: 'Dias', dataIndex: 'diasRestantes', render: (d) => <Chip size="small" label={d} color={d <= 30 ? 'warning' : 'default'} /> },
            ]}
          />
        </PageCard>

        <PageCard titulo="Pendências documentais (bloqueiam contratos)">
          <TabelaResponsiva
            rowKey="pessoaId"
            dados={data.pendenciasDocumentais}
            vazio="Nenhuma pendência."
            tituloCartao={(p) => (
              <Box sx={{ display: 'flex', gap: 1, alignItems: 'center', flexWrap: 'wrap' }}>
                <Link to={`/pessoas/${p.pessoaId}`}>{p.nome}</Link>
                <Typography variant="caption" color="text.secondary">{papeisLabel(p.papeis)}</Typography>
              </Box>
            )}
            colunas={[
              { title: 'Pessoa', dataIndex: 'nome', render: (n, r) => <Link to={`/pessoas/${r.pessoaId}`}>{n}</Link> },
              { title: 'Papéis', dataIndex: 'papeis', render: papeisLabel },
              {
                title: 'Faltando', dataIndex: 'tiposPendentes',
                render: (tipos: string[]) => (
                  <Box sx={{ display: 'flex', gap: 0.5, flexWrap: 'wrap' }}>
                    {tipos.map((t) => <Chip key={t} size="small" color="error" label={DOC_TIPO[t as keyof typeof DOC_TIPO] ?? t} />)}
                  </Box>
                ),
              },
            ]}
          />
        </PageCard>
      </Box>
    </Box>
  );
}
