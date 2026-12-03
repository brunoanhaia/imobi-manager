import { useState } from 'react';
import {
  Alert, App as AntApp, Button, Card, DatePicker, Form, Input, InputNumber, Modal,
  Popconfirm, Select, Space, Tag, Typography,
} from 'antd';
import { DownloadOutlined } from '@ant-design/icons';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import dayjs from 'dayjs';
import { MensalidadesApi, PessoasApi, PrestacaoApi, InformesApi, CobrancasApi } from '../../api/endpoints';
import type { CobrancaEmitida } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Mensalidade, MensalidadeStatus } from '../../api/types';
import { brl, competencia, dt, FORMA_PAGAMENTO, MENSALIDADE_STATUS, statusColor } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';

export default function FinanceiroList() {
  const { hasRole } = useAuth();
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [filtros, setFiltros] = useState<{ status?: string; competencia?: string; vencimentoDe?: string; vencimentoAte?: string; search?: string }>({});
  const [pagina, setPagina] = useState(1);
  const [baixando, setBaixando] = useState<Mensalidade | null>(null);
  const [prestacaoCompetencia, setPrestacaoCompetencia] = useState<dayjs.Dayjs | null>(dayjs().subtract(1, 'month').startOf('month'));
  const [prestacaoProprietario, setPrestacaoProprietario] = useState<number | undefined>();
  const [informeAno, setInformeAno] = useState<dayjs.Dayjs | null>(dayjs().startOf('year'));
  const [informeProprietario, setInformeProprietario] = useState<number | undefined>();

  const { data: proprietarios } = useQuery({
    queryKey: ['pessoas', 'proprietarios-financeiro'],
    queryFn: () => PessoasApi.listar({ papel: 'proprietario', tamanho: 100 }),
  });

  const { data, isLoading } = useQuery({
    queryKey: ['mensalidades', filtros, pagina],
    queryFn: () =>
      MensalidadesApi.listar({
        status: filtros.status === 'todos' ? undefined : filtros.status,
        competencia: filtros.competencia,
        vencimentoDe: filtros.vencimentoDe,
        vencimentoAte: filtros.vencimentoAte,
        search: filtros.search || undefined,
        pagina,
        tamanho: 20,
      }),
    placeholderData: keepPreviousData,
  });

  const estornar = useMutation({
    mutationFn: (id: number) => MensalidadesApi.estornar(id),
    onSuccess: () => {
      message.success('Baixa estornada.');
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const recibo = useMutation({
    mutationFn: (m: Mensalidade) => MensalidadesApi.recibo(m),
    onError: (e) => message.error(apiError(e).title),
  });

  const gerarPrestacao = useMutation({
    mutationFn: () => {
      const competencia = prestacaoCompetencia ?? dayjs().startOf('month');
      const proprietario = proprietarios?.items.find((p) => p.id === prestacaoProprietario);
      return PrestacaoApi.gerar(competencia.format('YYYY-MM-DD'), prestacaoProprietario!, proprietario?.nome ?? '');
    },
    onSuccess: () => message.success('Prestação de contas gerada.'),
    onError: (e) => message.error(apiError(e).title),
  });

  const gerarInforme = useMutation({
    mutationFn: () => {
      const ano = informeAno?.year() ?? dayjs().year();
      const proprietario = proprietarios?.items.find((p) => p.id === informeProprietario);
      return InformesApi.gerar(informeProprietario!, ano, proprietario?.nome ?? '');
    },
    onSuccess: () => message.success('Informe de rendimentos gerado.'),
    onError: (e) => message.error(apiError(e).title),
  });

  const emitirCobranca = useMutation({
    mutationFn: (v: { mensalidadeId: number; via: 'boleto' | 'pix' }) =>
      CobrancasApi.emitir(v.mensalidadeId, v.via),
    onSuccess: (cobranca) => {
      setCobrancaResult(cobranca);
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const [cobrancaResult, setCobrancaResult] = useState<CobrancaEmitida | null>(null);

  const podeBaixar = hasRole('Admin', 'Financeiro');
  const podePrestacao = hasRole('Admin', 'Financeiro');

  return (
    <Space direction="vertical" size="middle" style={{ width: '100%' }}>
      {podePrestacao && (
        <Card title="Prestação de contas e informes ao proprietário" size="small">
          <Space className="filtros-responsivos" wrap>
            <DatePicker
              picker="month"
              format="MM/YYYY"
              placeholder="Competência"
              value={prestacaoCompetencia}
              onChange={setPrestacaoCompetencia}
              disabledDate={(d) => d.isAfter(dayjs().endOf('month'))}
            />
            <Select
              showSearch
              optionFilterProp="label"
              placeholder="Proprietário"
              style={{ width: 260 }}
              value={prestacaoProprietario}
              onChange={(v) => { setPrestacaoProprietario(v); setInformeProprietario(v); }}
              options={(proprietarios?.items ?? []).map((p) => ({ value: p.id, label: p.nome }))}
            />
            <Button
              type="primary"
              disabled={!prestacaoProprietario || !prestacaoCompetencia}
              loading={gerarPrestacao.isPending}
              onClick={() => gerarPrestacao.mutate()}
            >
              Prestação mensal (PDF)
            </Button>
            <DatePicker
              picker="year"
              placeholder="Ano-calendário"
              value={informeAno}
              onChange={setInformeAno}
              disabledDate={(d) => d.isAfter(dayjs().endOf('year'))}
            />
            <Button
              disabled={!informeProprietario || !informeAno}
              loading={gerarInforme.isPending}
              onClick={() => gerarInforme.mutate()}
            >
              Informe de rendimentos do ano (PDF)
            </Button>
            <Typography.Text type="secondary" style={{ fontSize: 12 }}>
              Prestação: receitas, taxa de adm. e repasse líquido · Informe: ano-calendário para o IR do locador.
            </Typography.Text>
          </Space>
        </Card>
      )}

      <Card
        title="Financeiro — mensalidades"
        extra={<Typography.Text type="secondary">Repasse líquido = aluguel − taxa de administração</Typography.Text>}
      >
      <Space className="filtros-responsivos" style={{ marginBottom: 16 }} wrap>
        <Select
          placeholder="Status"
          allowClear
          style={{ width: 140 }}
          value={filtros.status}
          onChange={(v) => { setPagina(1); setFiltros((f) => ({ ...f, status: v })); }}
          options={[
            { value: 'todos', label: 'Todos' },
            ...Object.entries(MENSALIDADE_STATUS).map(([v, l]) => ({ value: v, label: l })),
          ]}
        />
        <DatePicker
          picker="month"
          placeholder="Competência"
          format="MM/YYYY"
          onChange={(d) => {
            setPagina(1);
            setFiltros((f) => ({ ...f, competencia: d ? d.startOf('month').format('YYYY-MM-DD') : undefined }));
          }}
        />
        <DatePicker
          placeholder="Vencimento a partir de"
          format="DD/MM/YYYY"
          onChange={(d) => {
            setPagina(1);
            setFiltros((f) => ({ ...f, vencimentoDe: d ? d.format('YYYY-MM-DD') : undefined }));
          }}
        />
        <Input.Search
          placeholder="Contrato, imóvel ou locatário"
          allowClear
          style={{ width: 260 }}
          onSearch={(v) => { setPagina(1); setFiltros((f) => ({ ...f, search: v })); }}
        />
      </Space>

      <TabelaResponsiva
        rowKey="id"
        carregando={isLoading}
        dados={data?.items ?? []}
        camposVisiveis={5}
        paginacao={{
          current: pagina,
          pageSize: 20,
          total: data?.total ?? 0,
          onChange: setPagina,
          showTotal: (t) => `${t} mensalidade(s)`,
        }}
        tituloCartao={(m) => (
          <Space size={6} wrap>
            <Link to={`/contratos/${m.contratoId}`} onClick={(e) => e.stopPropagation()}>{m.contratoNumero}</Link>
            <Tag color={statusColor(m.status)}>{MENSALIDADE_STATUS[m.status]}</Tag>
            <strong>{brl(m.valorTotal)}</strong>
          </Space>
        )}
        colunas={[
          { title: 'Contrato', dataIndex: 'contratoNumero', render: (n, r) => <Link to={`/contratos/${r.contratoId}`}>{n}</Link> },
          { title: 'Imóvel', dataIndex: 'imovelEndereco' },
          { title: 'Locatário', dataIndex: 'locatarioNome' },
          { title: 'Competência', dataIndex: 'competencia', render: competencia },
          { title: 'Vencimento', dataIndex: 'vencimento', render: dt },
          { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
          { title: 'Encargos', render: (_: unknown, r) => brl(r.valorCondominio + r.valorIptu) },
          { title: 'Total', dataIndex: 'valorTotal', render: (v: number) => <strong>{brl(v)}</strong> },
          { title: 'Repasse líq.', dataIndex: 'valorRepasseLiquido', render: brl },
          { title: 'Status', dataIndex: 'status', render: (s: MensalidadeStatus) => <Tag color={statusColor(s)}>{MENSALIDADE_STATUS[s]}</Tag> },
          {
            title: 'Atraso', dataIndex: 'diasAtraso',
            render: (d: number | null) => (d ? <Tag color="red">{d}d</Tag> : '—'),
          },
          {
            title: 'Multa + juros', dataIndex: 'multaMora',
            render: (multa: number | null, m) =>
              m.status === 'atrasado' && multa != null ? brl(multa + (m.jurosMora ?? 0)) : '—',
          },
          { title: 'Pago em', dataIndex: 'dataPagamento', render: dt },
          {
            title: 'Ações',
            render: (_: unknown, m: Mensalidade) => (
              <Space>
                {podeBaixar && (m.status === 'pendente' || m.status === 'atrasado') && (
                  <>
                    <a onClick={() => setBaixando(m)}>baixar</a>
                    <a onClick={() => emitirCobranca.mutate({ mensalidadeId: m.id, via: 'boleto' })}>boleto</a>
                    <a onClick={() => emitirCobranca.mutate({ mensalidadeId: m.id, via: 'pix' })}>PIX</a>
                  </>
                )}
                {podeBaixar && m.status === 'pago' && (
                  <>
                    <Popconfirm title="Estornar esta baixa?" onConfirm={() => estornar.mutate(m.id)}>
                      <Typography.Text type="danger" style={{ cursor: 'pointer' }}>estornar</Typography.Text>
                    </Popconfirm>
                    <a onClick={() => recibo.mutate(m)}><DownloadOutlined /> recibo</a>
                  </>
                )}
              </Space>
            ),
          },
        ]}
      />

      {baixando && (
        <BaixaModal
          mensalidade={baixando}
          onClose={() => setBaixando(null)}
          onSucesso={() => {
            setBaixando(null);
            qc.invalidateQueries({ queryKey: ['mensalidades'] });
            qc.invalidateQueries({ queryKey: ['dashboard'] });
          }}
        />
      )}

      {cobrancaResult && (
        <Modal
          open
          title={`Cobrança ${cobrancaResult.via.toUpperCase()} — ${brl(cobrancaResult.valor)}`}
          onCancel={() => setCobrancaResult(null)}
          footer={<Button onClick={() => setCobrancaResult(null)}>Fechar</Button>}
        >
          {cobrancaResult.simulada ? (
            <Alert
              type="warning"
              showIcon
              message="Cobrança SIMULADA — gateway inativo"
              description={cobrancaResult.observacao ?? 'Configure Boletos:Ativo e o provedor para emissão real.'}
              style={{ marginBottom: 16 }}
            />
          ) : (
            <Alert type="success" showIcon message={`Emitida via ${cobrancaResult.provedor}`} style={{ marginBottom: 16 }} />
          )}
          {cobrancaResult.linhaDigitavel && (
            <Typography.Paragraph copyable style={{ fontFamily: 'monospace' }}>
              {cobrancaResult.linhaDigitavel}
            </Typography.Paragraph>
          )}
          {cobrancaResult.pixCopiaECola && (
            <Typography.Paragraph copyable style={{ fontFamily: 'monospace', fontSize: 12, wordBreak: 'break-all' }}>
              {cobrancaResult.pixCopiaECola}
            </Typography.Paragraph>
          )}
          <Typography.Text type="secondary">
            Vencimento {dt(cobrancaResult.vencimento)} · a cobrança acompanha a baixa/estorno automaticamente.
          </Typography.Text>
        </Modal>
      )}
      </Card>
    </Space>
  );
}

function BaixaModal({
  mensalidade, onClose, onSucesso,
}: {
  mensalidade: Mensalidade;
  onClose: () => void;
  onSucesso: () => void;
}) {
  const { message } = AntApp.useApp();
  const [form] = Form.useForm();
  const [salvando, setSalvando] = useState(false);

  const confirmar = async () => {
    const v = await form.validateFields();
    setSalvando(true);
    try {
      await MensalidadesApi.baixar(mensalidade.id, {
        dataPagamento: v.dataPagamento?.format('YYYY-MM-DD'),
        valorPago: v.valorPago ?? undefined,
        formaPagamento: v.formaPagamento,
        observacao: v.observacao || undefined,
      });
      message.success(`Mensalidade de ${competencia(mensalidade.competencia)} baixada.`);
      onSucesso();
    } catch (e) {
      message.error(apiError(e).title);
    } finally {
      setSalvando(false);
    }
  };

  return (
    <Modal
      open
      title={`Baixa — ${mensalidade.contratoNumero} · ${competencia(mensalidade.competencia)} · ${brl(mensalidade.valorTotal)}`}
      onCancel={onClose}
      onOk={confirmar}
      confirmLoading={salvando}
      okText="Registrar pagamento"
    >
      <Form
        form={form}
        layout="vertical"
        initialValues={{
          dataPagamento: dayjs(),
          valorPago: mensalidade.valorTotal,
          formaPagamento: 'pix',
        }}
      >
        <Space size="large" style={{ display: 'flex' }} wrap>
          <Form.Item name="dataPagamento" label="Data do pagamento" rules={[{ required: true }]}>
            <DatePicker format="DD/MM/YYYY" placeholder="DD/MM/AAAA" disabledDate={(d) => d.isAfter(dayjs())} />
          </Form.Item>
          <Form.Item name="valorPago" label="Valor pago" rules={[{ required: true }]}>
            <InputNumber min={0.01} precision={2} prefix="R$" />
          </Form.Item>
          <Form.Item name="formaPagamento" label="Forma" rules={[{ required: true }]}>
            <Select style={{ width: 140 }} options={Object.entries(FORMA_PAGAMENTO).map(([v, l]) => ({ value: v, label: l }))} />
          </Form.Item>
        </Space>
        <Form.Item name="observacao" label="Observação (opcional)">
          <Input.TextArea rows={2} />
        </Form.Item>
        <Typography.Text type="secondary">O recibo em PDF fica disponível logo após registrar o pagamento.</Typography.Text>
      </Form>
    </Modal>
  );
}
