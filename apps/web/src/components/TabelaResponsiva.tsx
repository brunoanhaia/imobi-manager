import { useState } from 'react';
import type { ReactNode } from 'react';
import {
  Accordion,
  AccordionDetails,
  AccordionSummary,
  Box,
  Card,
  CardContent,
  Divider,
  LinearProgress,
  Pagination,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { Stack, Typography } from '../ui/layout';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';

export interface ColunaTabela<T> {
  title: string;
  dataIndex?: keyof T | string;
  key?: string;
  align?: 'left' | 'right' | 'center';
  render?: (valor: any, registro: T, indice: number) => ReactNode;
}

export interface PaginacaoTabela {
  current: number;
  pageSize: number;
  total: number;
  onChange: (pagina: number) => void;
  showTotal?: (total: number) => string;
}

interface Props<T extends object> {
  colunas: ColunaTabela<T>[];
  dados: T[];
  rowKey: keyof T | ((registro: T) => string | number);
  carregando?: boolean;
  paginacao?: PaginacaoTabela;
  onRowClick?: (registro: T) => void;
  tituloCartao?: (registro: T) => ReactNode;
  camposVisiveis?: number;
  vazio?: string;
}

function chaveDe<T extends object>(rowKey: keyof T | ((r: T) => string | number), registro: T): string {
  return String(typeof rowKey === 'function' ? rowKey(registro) : registro[rowKey]);
}

function valorDaColuna<T extends object>(coluna: ColunaTabela<T>, registro: T, indice: number): ReactNode {
  const valor = coluna.dataIndex ? (registro as Record<string, unknown>)[String(coluna.dataIndex)] : undefined;
  if (coluna.render) return coluna.render(valor, registro, indice);
  if (valor === null || valor === undefined || valor === '') return '—';
  return String(valor);
}

/**
 * Tabela no desktop e cartões empilhados no celular (RF-MOB-PAINEL-02).
 * No celular os campos principais ficam visíveis; o restante abre em um Accordion.
 */
export default function TabelaResponsiva<T extends object>({
  colunas, dados, rowKey, carregando, paginacao, onRowClick, tituloCartao,
  camposVisiveis = 4, vazio = 'Nenhum registro encontrado.',
}: Props<T>) {
  const theme = useTheme();
  const celular = useMediaQuery(theme.breakpoints.down('lg'));
  const [verMais, setVerMais] = useState<Record<string, boolean>>({});

  const colunaAcoes = colunas.find((c) => c.title === 'Ações' || c.key === 'acoes');
  const totalPaginas = paginacao ? Math.max(1, Math.ceil(paginacao.total / paginacao.pageSize)) : 1;

  const paginacaoRodape = paginacao && totalPaginas > 1 && (
    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} alignItems="center" justifyContent="flex-end" sx={{ py: 1.5 }}>
      {paginacao.showTotal && (
        <Typography variant="caption" color="text.secondary">
          {paginacao.showTotal(paginacao.total)}
        </Typography>
      )}
      <Pagination
        count={totalPaginas}
        page={paginacao.current}
        onChange={(_, p) => paginacao.onChange(p)}
        color="primary"
        showFirstButton
        showLastButton
      />
    </Stack>
  );

  if (!celular) {
    return (
      <Box>
        {carregando && <LinearProgress />}
        <TableContainer>
          <Table size="small" sx={{ minWidth: 860 }}>
            <TableHead>
              <TableRow>
                {colunas.map((c, i) => (
                  <TableCell key={c.key ?? c.title ?? i} align={c.align ?? 'left'} sx={{ fontWeight: 700, whiteSpace: 'nowrap' }}>
                    {c.title}
                  </TableCell>
                ))}
              </TableRow>
            </TableHead>
            <TableBody>
              {dados.length === 0 && !carregando ? (
                <TableRow>
                  <TableCell colSpan={colunas.length} align="center" sx={{ py: 4, color: 'text.secondary' }}>
                    {vazio}
                  </TableCell>
                </TableRow>
              ) : (
                dados.map((registro, indice) => (
                  <TableRow
                    key={chaveDe(rowKey, registro)}
                    hover={!!onRowClick}
                    onClick={onRowClick ? () => onRowClick(registro) : undefined}
                    sx={{ cursor: onRowClick ? 'pointer' : 'default' }}
                  >
                    {colunas.map((c, i) => (
                      <TableCell key={c.key ?? c.title ?? i} align={c.align ?? 'left'}>
                        {valorDaColuna(c, registro, indice)}
                      </TableCell>
                    ))}
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </TableContainer>
        {paginacaoRodape}
      </Box>
    );
  }

  const colunasDados = colunas.filter((c) => c !== colunaAcoes);
  const [principal, ...restantes] = colunasDados;
  const visiveis = restantes.slice(0, camposVisiveis);
  const ocultas = restantes.slice(camposVisiveis);

  const renderCampo = (coluna: ColunaTabela<T>, registro: T, indice: number, chave: string) => (
    <Stack key={chave} direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1.5} sx={{ py: 0.6 }}>
      <Typography variant="body2" color="text.secondary" sx={{ flexShrink: 0 }}>
        {coluna.title}
      </Typography>
      <Box sx={{ textAlign: 'right', minWidth: 0, wordBreak: 'break-word', '& a': { color: 'primary.main' } }}>
        {valorDaColuna(coluna, registro, indice)}
      </Box>
    </Stack>
  );

  return (
    <Box>
      {carregando && <LinearProgress sx={{ mb: 1 }} />}
      {dados.length === 0 && !carregando ? (
        <Box sx={{ py: 5, textAlign: 'center', color: 'text.secondary' }}>{vazio}</Box>
      ) : (
        <Stack spacing={1.5}>
          {dados.map((registro, indice) => {
            const chave = chaveDe(rowKey, registro);
            return (
              <Card key={chave} variant="outlined" sx={{ borderRadius: 2 }}>
                <CardContent sx={{ p: 1.5, '&:last-child': { pb: 1.5 } }}>
                  <Box
                    onClick={onRowClick ? () => onRowClick(registro) : undefined}
                    sx={{ cursor: onRowClick ? 'pointer' : 'default', mb: 0.5, fontWeight: 700, fontSize: 15 }}
                  >
                    {tituloCartao ? tituloCartao(registro) : valorDaColuna(principal, registro, indice)}
                  </Box>

                  <Stack divider={<Divider flexItem />} sx={{ mt: 0.5 }}>
                    {visiveis.map((c, i) => renderCampo(c, registro, indice, `${c.key ?? c.title}-${i}`))}
                  </Stack>

                  {ocultas.length > 0 && (
                    <Accordion
                      disableGutters
                      elevation={0}
                      expanded={!!verMais[chave]}
                      onChange={(_, aberto) => setVerMais((m) => ({ ...m, [chave]: aberto }))}
                      sx={{ mt: 0.5, '&:before': { display: 'none' }, background: 'transparent' }}
                    >
                      <AccordionSummary expandIcon={<ExpandMoreIcon />} sx={{ px: 0, minHeight: 40, '& .MuiAccordionSummary-content': { my: 0.5 } }}>
                        <Typography variant="body2" color="primary" fontWeight={600}>
                          Ver mais detalhes
                        </Typography>
                      </AccordionSummary>
                      <AccordionDetails sx={{ px: 0, pt: 0 }}>
                        <Stack divider={<Divider flexItem />}>
                          {ocultas.map((c, i) => renderCampo(c, registro, indice, `${c.key ?? c.title}-extra-${i}`))}
                        </Stack>
                      </AccordionDetails>
                    </Accordion>
                  )}

                  {colunaAcoes && (
                    <Box
                      onClick={(e) => e.stopPropagation()}
                      sx={{
                        display: 'flex', flexWrap: 'wrap', gap: 1.5, alignItems: 'center',
                        mt: 1, pt: 1, borderTop: '1px solid', borderColor: 'divider',
                        '& a, & button': { minHeight: 40, display: 'inline-flex', alignItems: 'center' },
                      }}
                    >
                      {valorDaColuna(colunaAcoes, registro, indice)}
                    </Box>
                  )}
                </CardContent>
              </Card>
            );
          })}
        </Stack>
      )}
      {paginacaoRodape}
    </Box>
  );
}
