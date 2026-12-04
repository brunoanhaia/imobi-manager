import { useEffect, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  Divider,
  FormControl,
  FormControlLabel,
  FormHelperText,
  FormLabel,
  Step,
  StepLabel,
  Stepper,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { Stack, Typography } from '../../ui/layout';
import { Controller, useForm, useWatch } from 'react-hook-form';
import dayjs from 'dayjs';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { apiError } from '../../api/client';
import { ClausulasApi, ContratosApi, ImoveisApi, PessoasApi } from '../../api/endpoints';
import type { ContratoInput, GarantiaTipo, Imovel, IndiceReajuste } from '../../api/types';
import { brl, DOC_TIPO, GARANTIA, INDICE, TIPO_IMOVEL } from '../../utils/format';
import PageCard from '../../ui/PageCard';
import { useToast } from '../../ui/Toast';
import { CampoAutocomplete, CampoData, CampoNumero, CampoRadio, CampoSelect, CampoTexto } from '../../ui/fields';

interface WizardValues {
  imovelId: number | null;
  dataInicio: dayjs.Dayjs | null;
  dataFim: dayjs.Dayjs | null;
  diaVencimento: number;
  valorAluguel: number;
  valorCondominio: number | null;
  valorIptu: number | null;
  taxaAdministracaoPercentual: number;
  garantia: GarantiaTipo;
  valorCaucao: number | null;
  seguroFiancaNome: string;
  indiceReajuste: IndiceReajuste;
  percentualReajusteFixo: number | null;
  multaRescisoriaAluguais: number;
  locatarios: number[];
  fiadorId: number | null;
  clausulaIds: number[];
  clausulasExtras: string;
  observacoes: string;
}

const etapas = ['Imóvel e vigência', 'Valores e garantia', 'Partes', 'Cláusulas', 'Revisão'];

export default function ContratoWizard() {
  const toast = useToast();
  const navigate = useNavigate();
  const theme = useTheme();
  const vertical = useMediaQuery(theme.breakpoints.down('md'));
  const [step, setStep] = useState(0);
  const [pendencias, setPendencias] = useState<{ pessoaId: number; pessoaNome: string; tiposPendentes: string[] }[]>([]);
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const [criando, setCriando] = useState(false);

  const { control, handleSubmit, trigger, setValue } = useForm<WizardValues>({
    defaultValues: {
      imovelId: null,
      dataInicio: null,
      dataFim: null,
      diaVencimento: 10,
      valorAluguel: 0,
      valorCondominio: 0,
      valorIptu: 0,
      taxaAdministracaoPercentual: 10,
      garantia: 'fiador',
      valorCaucao: null,
      seguroFiancaNome: '',
      indiceReajuste: 'igpm',
      percentualReajusteFixo: null,
      multaRescisoriaAluguais: 3,
      locatarios: [],
      fiadorId: null,
      clausulaIds: [],
      clausulasExtras: '',
      observacoes: '',
    },
  });

  const { data: imoveisDisponiveis } = useQuery({
    queryKey: ['imoveis', 'disponiveis-locacao'],
    queryFn: () => ImoveisApi.listar({ status: 'disponivel', tamanho: 100 }),
    placeholderData: keepPreviousData,
  });

  const locacionaveis = (imoveisDisponiveis?.items ?? []).filter((i) => i.finalidade !== 'venda');

  const { data: pessoas } = useQuery({
    queryKey: ['pessoas', 'ativas'],
    queryFn: () => PessoasApi.listar({ ativo: true, tamanho: 100 }),
    placeholderData: keepPreviousData,
  });

  const { data: clausulas } = useQuery({
    queryKey: ['clausulas', 'ativas'],
    queryFn: () => ClausulasApi.listar(true),
  });

  const imovelSelecionado = useWatch({ control, name: 'imovelId' });
  const garantia = useWatch({ control, name: 'garantia' });
  const indice = useWatch({ control, name: 'indiceReajuste' });
  const valores = useWatch({ control }) as WizardValues;
  const clausulaIds = (useWatch({ control, name: 'clausulaIds' }) as number[] | undefined) ?? [];

  const opcoesImovel = locacionaveis.map((i) => ({
    value: i.id,
    label: `${i.codigo} — ${i.endereco}, ${i.bairro} (${brl(i.valorAluguel)})`,
  }));
  const opcoesPessoa = (pessoas?.items ?? []).map((p) => ({
    value: p.id,
    label: `${p.nome}${p.cpfCnpj ? ` — ${p.cpfCnpj}` : ''}`,
  }));

  const imovelDetalhe = useQuery<Imovel | undefined>({
    queryKey: ['imovel', imovelSelecionado],
    queryFn: () => (imovelSelecionado ? ImoveisApi.obter(imovelSelecionado) : Promise.resolve(undefined)),
    enabled: !!imovelSelecionado,
  });

  useEffect(() => {
    if (!imovelSelecionado) return;
    const imovel = imoveisDisponiveis?.items.find((i) => i.id === imovelSelecionado && i.finalidade !== 'venda');
    if (imovel) {
      setValue('valorAluguel', imovel.valorAluguel ?? 0);
      setValue('valorCondominio', imovel.valorCondominio ?? 0);
      setValue('valorIptu', imovel.valorIptu ?? 0);
    }
  }, [imovelSelecionado, imoveisDisponiveis, setValue]);

  const totalMensal = (valores.valorAluguel ?? 0) + (valores.valorCondominio ?? 0) + (valores.valorIptu ?? 0);

  const submit = handleSubmit(async (v) => {
    setCriando(true);
    setPendencias([]);
    setErroGeral(null);

    const payload: ContratoInput = {
      imovelId: v.imovelId!,
      dataInicio: v.dataInicio!.format('YYYY-MM-DD'),
      dataFim: v.dataFim!.format('YYYY-MM-DD'),
      diaVencimento: v.diaVencimento,
      valorAluguel: v.valorAluguel,
      valorCondominio: v.valorCondominio ?? null,
      valorIptu: v.valorIptu ?? null,
      taxaAdministracaoPercentual: v.taxaAdministracaoPercentual,
      garantia: v.garantia,
      valorCaucao: v.garantia === 'caucao' ? (v.valorCaucao ?? null) : null,
      seguroFiancaNome: v.garantia === 'seguroFianca' ? (v.seguroFiancaNome ?? null) : null,
      indiceReajuste: v.indiceReajuste,
      percentualReajusteFixo: v.indiceReajuste === 'percentualFixo' ? (v.percentualReajusteFixo ?? null) : null,
      multaRescisoriaAluguais: v.multaRescisoriaAluguais,
      partes: [
        ...v.locatarios.map((pessoaId) => ({ pessoaId, papel: 'locatario' as const })),
        ...(v.garantia === 'fiador' && v.fiadorId ? [{ pessoaId: v.fiadorId, papel: 'fiador' as const }] : []),
      ],
      clausulaIds: v.clausulaIds ?? [],
      clausulasExtras: v.clausulasExtras || null,
      observacoes: v.observacoes || null,
    };

    try {
      const contrato = await ContratosApi.criar(payload);
      toast.success(`Contrato ${contrato.numero} gerado com sucesso.`);
      navigate(`/contratos/${contrato.id}`);
    } catch (e) {
      const err = apiError(e);
      const pend = (err.errors?.pendencias as { pessoaNome: string; pessoaId: number; tiposPendentes: string[] }[] | undefined);
      if (pend?.length) setPendencias(pend);
      else setErroGeral(err.title);
    } finally {
      setCriando(false);
    }
  });

  const camposPorEtapa: (keyof WizardValues)[][] = [
    ['imovelId', 'dataInicio', 'dataFim', 'diaVencimento'],
    [
      'valorAluguel', 'taxaAdministracaoPercentual', 'garantia', 'indiceReajuste', 'multaRescisoriaAluguais',
      ...(garantia === 'caucao' ? ['valorCaucao' as const] : []),
      ...(garantia === 'seguroFianca' ? ['seguroFiancaNome' as const] : []),
      ...(indice === 'percentualFixo' ? ['percentualReajusteFixo' as const] : []),
    ],
    ['locatarios', ...(garantia === 'fiador' ? ['fiadorId' as const] : [])],
    [],
    [],
  ];

  const irPara = async (destino: number) => {
    if (destino <= step) {
      setStep(destino);
      return;
    }
    const valido = await trigger(camposPorEtapa[step]);
    if (valido) setStep(destino);
  };

  const proximo = () => irPara(step + 1);

  const imovelInfo = imovelDetalhe.data;

  return (
    <Stack spacing={2}>
      <PageCard titulo="Novo contrato de locação">
        <Stepper activeStep={step} orientation={vertical ? 'vertical' : 'horizontal'} alternativeLabel={!vertical}>
          {etapas.map((label) => <Step key={label}><StepLabel>{label}</StepLabel></Step>)}
        </Stepper>
      </PageCard>

      {pendencias.length > 0 && (
        <Alert severity="error">
          <Typography sx={{ fontWeight: 700, mb: 0.5 }}>
            Contrato bloqueado por pendências documentais (RF-CONT-02)
          </Typography>
          <Stack component="ul" spacing={0.5} sx={{ pl: 2, m: 0 }}>
            {pendencias.map((p) => (
              <li key={p.pessoaId}>
                <Link to={`/pessoas/${p.pessoaId}`} target="_blank">{p.pessoaNome}</Link> — faltam:{' '}
                {p.tiposPendentes.map((t) => (
                  <Chip key={t} size="small" color="error" label={DOC_TIPO[t as keyof typeof DOC_TIPO] ?? t} sx={{ ml: 0.5 }} />
                ))}
              </li>
            ))}
          </Stack>
        </Alert>
      )}
      {erroGeral && <Alert severity="error">{erroGeral}</Alert>}

      <PageCard>
        <Box component="form" onSubmit={submit}>
          {step === 0 && (
            <Stack spacing={2}>
              <CampoAutocomplete
                control={control} name="imovelId" label="Imóvel (disponíveis para locação)"
                options={opcoesImovel} placeholder="Selecione o imóvel" rules={{ required: 'Selecione o imóvel' }}
              />
              {imovelInfo && (
                <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, 1fr)' }, gap: 2 }}>
                  <Box><Typography variant="caption" color="text.secondary">Tipo</Typography><Typography variant="body2">{TIPO_IMOVEL[imovelInfo.tipoImovel]}</Typography></Box>
                  <Box><Typography variant="caption" color="text.secondary">Proprietário</Typography><Typography variant="body2">{imovelInfo.proprietario.nome}</Typography></Box>
                  <Box><Typography variant="caption" color="text.secondary">Taxa adm.</Typography><Typography variant="body2">{imovelInfo.taxaAdministracaoPercentual}%</Typography></Box>
                </Box>
              )}
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <CampoData control={control} name="dataInicio" label="Início da locação" rules={{ required: 'Obrigatório' }} />
                <CampoData control={control} name="dataFim" label="Fim da locação" rules={{ required: 'Obrigatório' }} />
                <CampoNumero control={control} name="diaVencimento" label="Dia de vencimento (1–28)" min={1} max={28} step={1} rules={{ required: 'Obrigatório' }} />
              </Stack>
              <Typography variant="caption" color="text.secondary">
                Dica: início no meio do mês gera 1ª parcela proporcional (prorata die) e desloca o primeiro vencimento.
              </Typography>
            </Stack>
          )}

          {step === 1 && (
            <Stack spacing={2}>
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2 }}>
                <CampoNumero control={control} name="valorAluguel" label="Aluguel" prefix="R$" min={0.01} rules={{ required: 'Obrigatório' }} />
                <CampoNumero control={control} name="valorCondominio" label="Condomínio" prefix="R$" min={0} />
                <CampoNumero control={control} name="valorIptu" label="IPTU" prefix="R$" min={0} />
                <CampoNumero control={control} name="taxaAdministracaoPercentual" label="Taxa adm. (%)" suffix="%" min={0} max={100} rules={{ required: 'Obrigatório' }} />
              </Box>
              <CampoRadio
                control={control} name="garantia" label="Garantia"
                options={(Object.keys(GARANTIA) as GarantiaTipo[]).map((g) => ({ value: g, label: GARANTIA[g] }))}
              />
              {garantia === 'caucao' && (
                <CampoNumero control={control} name="valorCaucao" label="Valor da caução" prefix="R$" min={0.01} rules={{ required: 'Informe o valor da caução' }} />
              )}
              {garantia === 'seguroFianca' && (
                <CampoTexto control={control} name="seguroFiancaNome" label="Seguradora" rules={{ required: 'Informe a seguradora' }} />
              )}
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <CampoSelect
                  control={control} name="indiceReajuste" label="Reajuste anual por"
                  options={Object.entries(INDICE).map(([v, l]) => ({ value: v, label: l }))}
                  rules={{ required: 'Obrigatório' }}
                />
                {indice === 'percentualFixo' && (
                  <CampoNumero control={control} name="percentualReajusteFixo" label="Percentual fixo (%)" suffix="%" min={0.01} max={100} rules={{ required: 'Informe o percentual' }} />
                )}
                <CampoNumero control={control} name="multaRescisoriaAluguais" label="Multa rescisória (aluguéis)" min={0} max={12} step={1} rules={{ required: 'Obrigatório' }} />
              </Stack>
              <Typography variant="body2">Total mensal ao locatário: <strong>{brl(totalMensal)}</strong></Typography>
            </Stack>
          )}

          {step === 2 && (
            <Stack spacing={2}>
              <CampoAutocomplete
                control={control} name="locatarios" label="Locatário(s)" multiple
                options={opcoesPessoa} placeholder="Pessoas que assinam como locatárias"
                rules={{ validate: (v) => ((v as number[] | undefined)?.length ? true : 'Informe ao menos um locatário') }}
              />
              {garantia === 'fiador' && (
                <CampoAutocomplete
                  control={control} name="fiadorId" label="Fiador"
                  options={opcoesPessoa} placeholder="Pessoa que assina como fiador"
                  rules={{ required: 'A garantia por fiador exige um fiador' }}
                />
              )}
              <Typography variant="caption" color="text.secondary">
                Locatários e fiadores precisam ter os documentos obrigatórios <strong>aprovados</strong> no checklist,
                senão o contrato é bloqueado na geração.
              </Typography>
            </Stack>
          )}

          {step === 3 && (
            <Stack spacing={2}>
              <Controller
                control={control}
                name="clausulaIds"
                render={({ field }) => (
                  <FormControl>
                    <FormLabel sx={{ fontWeight: 600, fontSize: 13 }}>Cláusulas da biblioteca</FormLabel>
                    <Stack spacing={1} sx={{ mt: 1 }}>
                      {(clausulas ?? []).map((c) => (
                        <FormControlLabel
                          key={c.id}
                          sx={{ alignItems: 'flex-start', m: 0 }}
                          control={(
                            <Checkbox
                              checked={field.value?.includes(c.id) ?? false}
                              onChange={(e) => {
                                const atual = field.value ?? [];
                                field.onChange(e.target.checked ? [...atual, c.id] : atual.filter((id) => id !== c.id));
                              }}
                            />
                          )}
                          label={(
                            <Box>
                              <Typography variant="body2" fontWeight={700}>{c.titulo}</Typography>
                              <Typography variant="caption" color="text.secondary" display="block">
                                {c.texto.length > 160 ? `${c.texto.slice(0, 160)}…` : c.texto}
                              </Typography>
                            </Box>
                          )}
                        />
                      ))}
                    </Stack>
                    {field.value?.length === 0 && <FormHelperText>Nenhuma cláusula selecionada (opcional).</FormHelperText>}
                  </FormControl>
                )}
              />
              <CampoTexto control={control} name="clausulasExtras" label="Disposições especiais (texto adicional)" multiline rows={4} placeholder="Condições específicas desta locação…" />
              <CampoTexto control={control} name="observacoes" label="Observações internas" multiline rows={2} />
            </Stack>
          )}

          {step === 4 && (
            <Stack spacing={2}>
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2 }}>
                <Box><Typography variant="caption" color="text.secondary">Imóvel</Typography><Typography variant="body2">{imovelInfo?.codigo} — {imovelInfo?.logradouro}, {imovelInfo?.numero}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Proprietário</Typography><Typography variant="body2">{imovelInfo?.proprietario.nome}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Vigência</Typography><Typography variant="body2">{valores.dataInicio?.format('DD/MM/YYYY')} → {valores.dataFim?.format('DD/MM/YYYY')}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Vencimento</Typography><Typography variant="body2">dia {valores.diaVencimento}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Aluguel</Typography><Typography variant="body2">{brl(valores.valorAluguel)}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Condomínio</Typography><Typography variant="body2">{brl(valores.valorCondominio ?? 0)}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">IPTU</Typography><Typography variant="body2">{brl(valores.valorIptu ?? 0)}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Taxa adm.</Typography><Typography variant="body2">{valores.taxaAdministracaoPercentual}%</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Garantia</Typography><Typography variant="body2">{GARANTIA[valores.garantia]}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Reajuste</Typography><Typography variant="body2">{INDICE[valores.indiceReajuste]}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Multa</Typography><Typography variant="body2">{valores.multaRescisoriaAluguais} aluguel(is)</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Total mensal</Typography><Typography variant="body2"><strong>{brl(totalMensal)}</strong></Typography></Box>
                <Box sx={{ gridColumn: { md: 'span 2' } }}>
                  <Typography variant="caption" color="text.secondary">Cláusulas selecionadas</Typography>
                  <Typography variant="body2">{clausulaIds.length} cláusula(s) da biblioteca</Typography>
                </Box>
              </Box>
            </Stack>
          )}

          <Divider sx={{ my: 3 }} />
          <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
            {step > 0 && <Button onClick={() => setStep(step - 1)}>Voltar</Button>}
            {step < 4 && <Button variant="contained" onClick={proximo}>Avançar</Button>}
            {step === 4 && (
              <Button type="submit" variant="contained" disabled={criando}>
                {criando ? 'Gerando…' : 'Gerar contrato e mensalidades'}
              </Button>
            )}
          </Stack>
        </Box>
      </PageCard>
    </Stack>
  );
}
