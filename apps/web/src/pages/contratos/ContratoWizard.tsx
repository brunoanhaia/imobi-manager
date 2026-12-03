import { useState } from 'react';
import {
  Alert, App as AntApp, Button, Card, Checkbox, DatePicker, Descriptions, Form,
  Input, InputNumber, Radio, Select, Space, Steps, Tag, Typography,
} from 'antd';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import dayjs from 'dayjs';
import { apiError } from '../../api/client';
import { ClausulasApi, ContratosApi, ImoveisApi, PessoasApi } from '../../api/endpoints';
import type { ContratoInput, GarantiaTipo, Imovel, IndiceReajuste } from '../../api/types';
import { brl, DOC_TIPO, GARANTIA, INDICE, TIPO_IMOVEL } from '../../utils/format';

interface WizardValues {
  imovelId: number;
  dataInicio: dayjs.Dayjs;
  dataFim: dayjs.Dayjs;
  diaVencimento: number;
  valorAluguel: number;
  valorCondominio: number | null;
  valorIptu: number | null;
  taxaAdministracaoPercentual: number;
  garantia: GarantiaTipo;
  valorCaucao: number | null;
  seguroFiancaNome: string | null;
  indiceReajuste: IndiceReajuste;
  percentualReajusteFixo: number | null;
  multaRescisoriaAluguais: number;
  locatarios: number[];
  fiadorId: number | null;
  clausulaIds: number[];
  clausulasExtras: string | null;
  observacoes: string | null;
}

export default function ContratoWizard() {
  const { message } = AntApp.useApp();
  const navigate = useNavigate();
  const [step, setStep] = useState(0);
  const [form] = Form.useForm<WizardValues>();
  const [pendencias, setPendencias] = useState<{ pessoaId: number; pessoaNome: string; tiposPendentes: string[] }[]>([]);
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const [criando, setCriando] = useState(false);

  const { data: imoveisDisponiveis } = useQuery({
    queryKey: ['imoveis', 'disponiveis-locacao'],
    queryFn: () => ImoveisApi.listar({ status: 'disponivel', tamanho: 100 }),
    placeholderData: keepPreviousData,
  });

  /// Contrato de locação exige finalidade Locação ou Ambas (venda-only fica fora).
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

  const imovelSelecionado = Form.useWatch('imovelId', form);
  const garantia = Form.useWatch('garantia', form);
  const indice = Form.useWatch('indiceReajuste', form);
  const valores = Form.useWatch(['valorAluguel', 'valorCondominio', 'valorIptu', 'taxaAdministracaoPercentual'], form);

  const imovelDetalhe = useQuery<Imovel | undefined>({
    queryKey: ['imovel', imovelSelecionado],
    queryFn: () => (imovelSelecionado ? ImoveisApi.obter(imovelSelecionado) : Promise.resolve(undefined)),
    enabled: !!imovelSelecionado,
  });

  const aoSelecionarImovel = (imovelId: number) => {
    const imovel = locacionaveis.find((i) => i.id === imovelId);
    if (imovel) {
      form.setFieldsValue({
        valorAluguel: imovel.valorAluguel,
        valorCondominio: imovel.valorCondominio,
        valorIptu: imovel.valorIptu,
      });
    }
  };

  const submit = async () => {
    const v = await form.validateFields();
    setCriando(true);
    setPendencias([]);
    setErroGeral(null);

    const payload: ContratoInput = {
      imovelId: v.imovelId,
      dataInicio: v.dataInicio.format('YYYY-MM-DD'),
      dataFim: v.dataFim.format('YYYY-MM-DD'),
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
      message.success(`Contrato ${contrato.numero} gerado com sucesso.`);
      navigate(`/contratos/${contrato.id}`);
    } catch (e) {
      const err = apiError(e);
      const pend = (err.errors?.pendencias as { pessoaNome: string; pessoaId: number; tiposPendentes: string[] }[] | undefined);
      if (pend?.length) setPendencias(pend);
      else setErroGeral(err.title);
    } finally {
      setCriando(false);
    }
  };

  const irPara = (destino: number) => {
    if (destino > step) {
      form
        .validateFields(
          destino === 1
            ? ['imovelId', 'dataInicio', 'dataFim', 'diaVencimento']
            : destino === 2
              ? ['valorAluguel', 'taxaAdministracaoPercentual', 'garantia', 'indiceReajuste', 'multaRescisoriaAluguais', 'locatarios']
              : [],
        )
        .then(() => setStep(destino))
        .catch(() => undefined);
    } else {
      setStep(destino);
    }
  };

  const imovelInfo = imovelDetalhe.data;
  const totalMensal =
    (valores?.[0] ?? 0) + (valores?.[1] ?? 0) + (valores?.[2] ?? 0);

  return (
    <Space direction="vertical" style={{ width: '100%' }} size="middle">
      <Card title="Novo contrato de locação">
        <Steps
          size="small"
          responsive
          current={step}
          onChange={irPara}
          items={[
            { title: 'Imóvel e vigência' },
            { title: 'Valores e garantia' },
            { title: 'Partes' },
            { title: 'Cláusulas' },
            { title: 'Revisão' },
          ]}
        />
      </Card>

      {pendencias.length > 0 && (
        <Alert
          type="error"
          showIcon
          message="Contrato bloqueado por pendências documentais (RF-CONT-02)"
          description={
            <ul style={{ margin: 0, paddingLeft: 16 }}>
              {pendencias.map((p) => (
                <li key={p.pessoaId}>
                  <Link to={`/pessoas/${p.pessoaId}`} target="_blank">{p.pessoaNome}</Link> — faltam:{' '}
                  {p.tiposPendentes.map((t) => (
                    <Tag key={t} color="red">{DOC_TIPO[t as keyof typeof DOC_TIPO] ?? t}</Tag>
                  ))}
                </li>
              ))}
            </ul>
          }
        />
      )}
      {erroGeral && <Alert type="error" showIcon message={erroGeral} />}

      <Card>
        <Form form={form} layout="vertical" initialValues={{ diaVencimento: 10, garantia: 'fiador', indiceReajuste: 'igpm', multaRescisoriaAluguais: 3, taxaAdministracaoPercentual: 10, clausulaIds: [] }}>
          <div style={{ display: step === 0 ? 'block' : 'none' }}>
            <Form.Item name="imovelId" label="Imóvel (disponíveis para locação)" rules={[{ required: true, message: 'Selecione o imóvel' }]}>
              <Select
                showSearch
                optionFilterProp="label"
                placeholder="Selecione o imóvel"
                onChange={(v: number) => aoSelecionarImovel(v)}
                options={locacionaveis.map((i) => ({
                  value: i.id,
                  label: `${i.codigo} — ${i.endereco}, ${i.bairro} (${brl(i.valorAluguel)})`,
                }))}
              />
            </Form.Item>
            {imovelInfo && (
              <Descriptions size="small" bordered column={{ xs: 1, md: 3 }} style={{ marginBottom: 16 }}>
                <Descriptions.Item label="Tipo">{TIPO_IMOVEL[imovelInfo.tipoImovel]}</Descriptions.Item>
                <Descriptions.Item label="Proprietário">{imovelInfo.proprietario.nome}</Descriptions.Item>
                <Descriptions.Item label="Taxa adm.">{imovelInfo.taxaAdministracaoPercentual}%</Descriptions.Item>
              </Descriptions>
            )}
            <Space size="large" wrap style={{ display: 'flex' }}>
              <Form.Item name="dataInicio" label="Início da locação" rules={[{ required: true, message: 'Obrigatório' }]}>
                <DatePicker format="DD/MM/YYYY" placeholder="DD/MM/AAAA" />
              </Form.Item>
              <Form.Item name="dataFim" label="Fim da locação" rules={[{ required: true, message: 'Obrigatório' }]}>
                <DatePicker format="DD/MM/YYYY" placeholder="DD/MM/AAAA" />
              </Form.Item>
              <Form.Item name="diaVencimento" label="Dia de vencimento (1–28)" rules={[{ required: true }]}>
                <InputNumber min={1} max={28} inputMode="numeric" style={{ width: '100%' }} />
              </Form.Item>
            </Space>
            <Typography.Text type="secondary">
              Dica: início no meio do mês gera 1ª parcela proporcional (prorata die) e desloca o primeiro vencimento.
            </Typography.Text>
          </div>

          <div style={{ display: step === 1 ? 'block' : 'none' }}>
            <Space size="large" wrap style={{ display: 'flex' }}>
              <Form.Item name="valorAluguel" label="Aluguel" rules={[{ required: true, message: 'Obrigatório' }]}>
                <InputNumber min={0.01} precision={2} prefix="R$" inputMode="decimal" style={{ width: '100%' }} />
              </Form.Item>
              <Form.Item name="valorCondominio" label="Condomínio">
                <InputNumber min={0} precision={2} prefix="R$" inputMode="decimal" style={{ width: '100%' }} />
              </Form.Item>
              <Form.Item name="valorIptu" label="IPTU">
                <InputNumber min={0} precision={2} prefix="R$" inputMode="decimal" style={{ width: '100%' }} />
              </Form.Item>
              <Form.Item name="taxaAdministracaoPercentual" label="Taxa adm. (%)" rules={[{ required: true }]}>
                <InputNumber min={0} max={100} precision={2} addonAfter="%" inputMode="decimal" style={{ width: '100%' }} />
              </Form.Item>
            </Space>
            <Form.Item name="garantia" label="Garantia" rules={[{ required: true }]}>
              <Radio.Group>
                {(Object.keys(GARANTIA) as GarantiaTipo[]).map((g) => (
                  <Radio key={g} value={g}>{GARANTIA[g]}</Radio>
                ))}
              </Radio.Group>
            </Form.Item>
            {garantia === 'caucao' && (
              <Form.Item name="valorCaucao" label="Valor da caução" rules={[{ required: true, message: 'Informe o valor da caução' }]}>
                <InputNumber min={0.01} precision={2} prefix="R$" inputMode="decimal" style={{ width: '100%' }} />
              </Form.Item>
            )}
            {garantia === 'seguroFianca' && (
              <Form.Item name="seguroFiancaNome" label="Seguradora" rules={[{ required: true, message: 'Informe a seguradora' }]}>
                <Input />
              </Form.Item>
            )}
            <Space size="large" wrap style={{ display: 'flex' }}>
              <Form.Item name="indiceReajuste" label="Reajuste anual por" rules={[{ required: true }]}>
                <Select style={{ width: 180 }} options={Object.entries(INDICE).map(([v, l]) => ({ value: v, label: l }))} />
              </Form.Item>
              {indice === 'percentualFixo' && (
                <Form.Item name="percentualReajusteFixo" label="Percentual fixo (%)" rules={[{ required: true, message: 'Informe o percentual' }]}>
                  <InputNumber min={0.01} max={100} precision={2} addonAfter="%" inputMode="decimal" style={{ width: '100%' }} />
                </Form.Item>
              )}
              <Form.Item name="multaRescisoriaAluguais" label="Multa rescisória (aluguéis)" rules={[{ required: true }]}>
                <InputNumber min={0} max={12} inputMode="numeric" style={{ width: '100%' }} />
              </Form.Item>
            </Space>
            <Typography.Text>Total mensal ao locatário: <strong>{brl(totalMensal)}</strong></Typography.Text>
          </div>

          <div style={{ display: step === 2 ? 'block' : 'none' }}>
            <Form.Item name="locatarios" label="Locatário(s)" rules={[{ required: true, message: 'Informe ao menos um locatário' }]}>
              <Select
                mode="multiple"
                showSearch
                optionFilterProp="label"
                placeholder="Pessoas que assinam como locatárias"
                options={(pessoas?.items ?? []).map((p) => ({ value: p.id, label: `${p.nome}${p.cpfCnpj ? ` — ${p.cpfCnpj}` : ''}` }))}
              />
            </Form.Item>
            {garantia === 'fiador' && (
              <Form.Item name="fiadorId" label="Fiador" rules={[{ required: true, message: 'A garantia por fiador exige um fiador' }]}>
                <Select
                  showSearch
                  optionFilterProp="label"
                  placeholder="Pessoa que assina como fiador"
                  options={(pessoas?.items ?? []).map((p) => ({ value: p.id, label: `${p.nome}${p.cpfCnpj ? ` — ${p.cpfCnpj}` : ''}` }))}
                />
              </Form.Item>
            )}
            <Typography.Text type="secondary">
              Locatários e fiadores precisam ter os documentos obrigatórios <strong>aprovados</strong> no checklist,
              senão o contrato é bloqueado na geração.
            </Typography.Text>
          </div>

          <div style={{ display: step === 3 ? 'block' : 'none' }}>
            <Form.Item name="clausulaIds" label="Cláusulas da biblioteca">
              <Checkbox.Group style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                {(clausulas ?? []).map((c) => (
                  <Checkbox key={c.id} value={c.id}>
                    <Typography.Text strong>{c.titulo}</Typography.Text>
                    <Typography.Paragraph type="secondary" style={{ margin: 0, fontSize: 12, whiteSpace: 'normal' }}>
                      {c.texto.length > 160 ? `${c.texto.slice(0, 160)}…` : c.texto}
                    </Typography.Paragraph>
                  </Checkbox>
                ))}
              </Checkbox.Group>
            </Form.Item>
            <Form.Item name="clausulasExtras" label="Disposições especiais (texto adicional)">
              <Input.TextArea rows={4} placeholder="Condições específicas desta locação…" />
            </Form.Item>
          </div>

          <div style={{ display: step === 4 ? 'block' : 'none' }}>
            {imovelInfo && valores && (
              <Descriptions bordered column={{ xs: 1, md: 2 }} size="small">
                <Descriptions.Item label="Imóvel">{imovelInfo.codigo} — {imovelInfo.logradouro}, {imovelInfo.numero}</Descriptions.Item>
                <Descriptions.Item label="Proprietário">{imovelInfo.proprietario.nome}</Descriptions.Item>
                <Descriptions.Item label="Vigência">{form.getFieldValue('dataInicio')?.format('DD/MM/YYYY')} → {form.getFieldValue('dataFim')?.format('DD/MM/YYYY')}</Descriptions.Item>
                <Descriptions.Item label="Vencimento">dia {form.getFieldValue('diaVencimento')}</Descriptions.Item>
                <Descriptions.Item label="Aluguel">{brl(valores[0])}</Descriptions.Item>
                <Descriptions.Item label="Condomínio">{brl(valores[1] ?? 0)}</Descriptions.Item>
                <Descriptions.Item label="IPTU">{brl(valores[2] ?? 0)}</Descriptions.Item>
                <Descriptions.Item label="Taxa adm.">{valores[3]}%</Descriptions.Item>
                <Descriptions.Item label="Garantia">{GARANTIA[form.getFieldValue('garantia') as GarantiaTipo]}</Descriptions.Item>
                <Descriptions.Item label="Reajuste">{INDICE[form.getFieldValue('indiceReajuste') as IndiceReajuste]}</Descriptions.Item>
                <Descriptions.Item label="Multa">{form.getFieldValue('multaRescisoriaAluguais')} aluguel(is)</Descriptions.Item>
                <Descriptions.Item label="Total mensal"><strong>{brl(totalMensal)}</strong></Descriptions.Item>
              </Descriptions>
            )}
          </div>
        </Form>

        <Space style={{ marginTop: 24 }} wrap>
          {step > 0 && <Button onClick={() => irPara(step - 1)}>Voltar</Button>}
          {step < 4 && <Button type="primary" onClick={() => irPara(step + 1)}>Avançar</Button>}
          {step === 4 && (
            <Button type="primary" loading={criando} onClick={submit}>
              Gerar contrato e mensalidades
            </Button>
          )}
        </Space>
      </Card>
    </Space>
  );
}
