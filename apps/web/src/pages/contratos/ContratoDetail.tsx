import { useState } from 'react';
import {
  App as AntApp, Button, Card, Collapse, DatePicker, Descriptions, Form, Input,
  InputNumber, Modal, Space, Tag, Typography,
} from 'antd';
import { DownloadOutlined } from '@ant-design/icons';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router-dom';
import dayjs from 'dayjs';
import { ContratosApi, IndicesApi, MensalidadesApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Contrato, MensalidadeStatus } from '../../api/types';
import {
  brl, competencia, CONTRATO_STATUS, contratoStatusColor, dt,
  GARANTIA, INDICE, MENSALIDADE_STATUS, statusColor,
} from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import VistoriasCard from './VistoriasCard';
import TabelaResponsiva from '../../components/TabelaResponsiva';

export default function ContratoDetail() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { hasRole } = useAuth();
  const { message, modal } = AntApp.useApp();
  const qc = useQueryClient();
  const contratoId = Number(id);
  const [pagina, setPagina] = useState(1);

  const { data: contrato } = useQuery<Contrato>({
    queryKey: ['contrato', contratoId],
    queryFn: () => ContratosApi.obter(contratoId),
  });

  const { data: mensalidades } = useQuery({
    queryKey: ['mensalidades', 'contrato', contratoId, pagina],
    queryFn: () => MensalidadesApi.listar({ contratoId, pagina, tamanho: 12 }),
    placeholderData: keepPreviousData,
  });

  const pdf = useMutation({
    mutationFn: () => ContratosApi.pdf(contratoId, contrato!.numero),
    onError: (e) => message.error(apiError(e).title),
  });

  const encerrar = useMutation({
    mutationFn: (v: { dataEfetiva: string; motivo: string | null }) =>
      ContratosApi.encerrar(contratoId, v.dataEfetiva, v.motivo),
    onSuccess: (r: { status: string; multaCobrada: number; mensalidadesCanceladas: number }) => {
      modal.success({
        title: `Contrato ${CONTRATO_STATUS[r.status as keyof typeof CONTRATO_STATUS].toLowerCase()}`,
        content: (
          <div>
            <p>Multa rescisória: <strong>{brl(r.multaCobrada)}</strong></p>
            <p>Mensalidades futuras canceladas: <strong>{r.mensalidadesCanceladas}</strong></p>
            <p>O imóvel voltou a <strong>Disponível</strong>.</p>
          </div>
        ),
      });
      qc.invalidateQueries({ queryKey: ['contrato', contratoId] });
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const renovar = useMutation({
    mutationFn: (v: { novaDataFim: string; novoValorAluguel: number | null }) =>
      ContratosApi.renovar(contratoId, v.novaDataFim, v.novoValorAluguel),
    onSuccess: () => {
      message.success('Contrato renovado.');
      qc.invalidateQueries({ queryKey: ['contrato', contratoId] });
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const reajustar = useMutation({
    mutationFn: (v: { competencia: string; percentual: number }) =>
      ContratosApi.reajustar(contratoId, v.competencia, v.percentual),
    onSuccess: (r: { valorAnterior: number; valorNovo: number; mensalidadesAtualizadas: number }) => {
      modal.success({
        title: 'Reajuste aplicado',
        content: (
          <div>
            <p>Aluguel: <strong>{brl(r.valorAnterior)}</strong> → <strong>{brl(r.valorNovo)}</strong></p>
            <p>Mensalidades pendentes atualizadas: <strong>{r.mensalidadesAtualizadas}</strong></p>
          </div>
        ),
      });
      qc.invalidateQueries({ queryKey: ['contrato', contratoId] });
      qc.invalidateQueries({ queryKey: ['mensalidades'] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  if (!contrato) return <Card loading />;

  const podeGerir = hasRole('Admin', 'Corretor') && contrato.status === 'ativo';
  const secoes = contrato.clausulasTexto.split('\n\n').map((secao, i) => {
    const idx = secao.indexOf('\n');
    const titulo = idx < 0 ? secao : secao.slice(0, idx);
    const texto = idx < 0 ? '' : secao.slice(idx + 1).trim();
    return { key: String(i), titulo: titulo.replace(/^## /, ''), texto };
  });

  return (
    <Space direction="vertical" style={{ width: '100%' }} size="middle">
      <Card
        title={
          <Space>
            {contrato.numero}
            <Tag color={contratoStatusColor(contrato.status)}>{CONTRATO_STATUS[contrato.status]}</Tag>
          </Space>
        }
        extra={
          <Space wrap>
            <Button icon={<DownloadOutlined />} onClick={() => pdf.mutate()} loading={pdf.isPending}>
              PDF do contrato
            </Button>
            {podeGerir && (
              <>
                <EncerrarModal onConfirm={(v) => encerrar.mutate(v)} />
                <RenovarModal dataFimAtual={contrato.dataFim} onConfirm={(v) => renovar.mutate(v)} />
                <ReajustarModal dataFim={contrato.dataFim} onConfirm={(v) => reajustar.mutate(v)} />
              </>
            )}
            <Button onClick={() => navigate('/contratos')}>Voltar</Button>
          </Space>
        }
      >
        <Descriptions bordered size="small" column={{ xs: 1, md: 3 }}>
          <Descriptions.Item label="Imóvel" span={2}>
            <Link to={`/imoveis/${contrato.imovelId}`}>{contrato.imovelCodigo}</Link> — {contrato.imovelEndereco}, {contrato.imovelBairro}, {contrato.imovelCidade}
          </Descriptions.Item>
          <Descriptions.Item label="Proprietário">{contrato.proprietarioNome}</Descriptions.Item>
          <Descriptions.Item label="Vigência">{dt(contrato.dataInicio)} → {dt(contrato.dataFim)} ({contrato.prazoMeses} competências)</Descriptions.Item>
          <Descriptions.Item label="Vencimento">dia {contrato.diaVencimento}</Descriptions.Item>
          <Descriptions.Item label="Multa rescisória">{contrato.multaRescisoriaAluguais} aluguel(is)</Descriptions.Item>
          <Descriptions.Item label="Aluguel">{brl(contrato.valorAluguel)}</Descriptions.Item>
          <Descriptions.Item label="Condomínio">{brl(contrato.valorCondominio)}</Descriptions.Item>
          <Descriptions.Item label="IPTU">{brl(contrato.valorIptu)}</Descriptions.Item>
          <Descriptions.Item label="Total mensal"><strong>{brl(contrato.valorTotalMensal)}</strong></Descriptions.Item>
          <Descriptions.Item label="Taxa adm.">{contrato.taxaAdministracaoPercentual}%</Descriptions.Item>
          <Descriptions.Item label="Repasse líquido ao proprietário">{brl(Math.round(contrato.valorAluguel * (1 - contrato.taxaAdministracaoPercentual / 100) * 100) / 100)}</Descriptions.Item>
          <Descriptions.Item label="Garantia">
            {GARANTIA[contrato.garantia]}
            {contrato.garantia === 'caucao' && ` — ${brl(contrato.valorCaucao ?? 0)}`}
            {contrato.garantia === 'seguroFianca' && ` — ${contrato.seguroFiancaNome}`}
          </Descriptions.Item>
          <Descriptions.Item label="Reajuste">
            {INDICE[contrato.indiceReajuste]}
            {contrato.indiceReajuste === 'percentualFixo' && ` — ${contrato.percentualReajusteFixo}%`}
          </Descriptions.Item>
          <Descriptions.Item label="Partes">
            {contrato.partes.map((p) => (
              <Tag key={p.pessoaId} color={p.papel === 'locatario' ? 'blue' : 'purple'}>
                <Link to={`/pessoas/${p.pessoaId}`}>{p.nome}</Link> ({p.papel === 'locatario' ? 'locatário' : 'fiador'})
              </Tag>
            ))}
          </Descriptions.Item>
          {contrato.multaCobrada != null && (
            <Descriptions.Item label="Multa cobrada">{brl(contrato.multaCobrada)}</Descriptions.Item>
          )}
          {contrato.motivoEncerramento && (
            <Descriptions.Item label="Motivo do encerramento" span={2}>{contrato.motivoEncerramento}</Descriptions.Item>
          )}
        </Descriptions>
      </Card>

      <Card title="Mensalidades geradas" size="small">
        <TabelaResponsiva
          rowKey="id"
          dados={mensalidades?.items ?? []}
          paginacao={{ current: pagina, pageSize: 12, total: mensalidades?.total ?? 0, onChange: setPagina }}
          tituloCartao={(m) => (
            <Space size={6} wrap>
              <span>#{m.sequencia} — {competencia(m.competencia)}</span>
              <Tag color={statusColor(m.status)}>{MENSALIDADE_STATUS[m.status]}</Tag>
              <strong>{brl(m.valorTotal)}</strong>
            </Space>
          )}
          colunas={[
            { title: 'Seq.', dataIndex: 'sequencia', width: 60 },
            { title: 'Competência', dataIndex: 'competencia', render: competencia },
            { title: 'Vencimento', dataIndex: 'vencimento', render: dt },
            { title: 'Aluguel', dataIndex: 'valorAluguel', render: brl },
            { title: 'Cond.', dataIndex: 'valorCondominio', render: brl },
            { title: 'IPTU', dataIndex: 'valorIptu', render: brl },
            { title: 'Total', dataIndex: 'valorTotal', render: brl },
            { title: 'Status', dataIndex: 'status', render: (s: MensalidadeStatus) => <Tag color={statusColor(s)}>{MENSALIDADE_STATUS[s]}</Tag> },
            { title: 'Pago em', dataIndex: 'dataPagamento', render: dt },
          ]}
        />
      </Card>

      <Card title="Cláusulas do contrato (texto consolidado)" size="small">
        <Collapse
          items={secoes.map((s) => ({
            key: s.key,
            label: <Typography.Text strong>{s.titulo}</Typography.Text>,
            children: <Typography.Paragraph style={{ whiteSpace: 'pre-line' }}>{s.texto}</Typography.Paragraph>,
          }))}
          defaultActiveKey={['0']}
        />
      </Card>

      <VistoriasCard contratoId={contrato.id} />

      {contrato.reajustes.length > 0 && (
        <Card title="Histórico de reajustes" size="small">
          <TabelaResponsiva
            rowKey="id"
            dados={contrato.reajustes}
            tituloCartao={(r) => (
              <Space size={6} wrap>
                <span>{competencia(r.competencia)}</span>
                <Tag>{r.percentual}%</Tag>
                <span>{brl(r.valorAnterior)} → <strong>{brl(r.valorNovo)}</strong></span>
              </Space>
            )}
            colunas={[
              { title: 'A partir de', dataIndex: 'competencia', render: competencia },
              { title: 'Índice', dataIndex: 'indice', render: (i: keyof typeof INDICE) => INDICE[i] },
              { title: 'Percentual', dataIndex: 'percentual', render: (p: number) => `${p}%` },
              { title: 'De', dataIndex: 'valorAnterior', render: brl },
              { title: 'Para', dataIndex: 'valorNovo', render: brl },
              { title: 'Aplicado em', dataIndex: 'aplicadoEm', render: dt },
            ]}
          />
        </Card>
      )}
    </Space>
  );
}

function EncerrarModal({ onConfirm }: { onConfirm: (v: { dataEfetiva: string; motivo: string | null }) => void }) {
  const [aberto, setAberto] = useState(false);
  const [form] = Form.useForm();

  return (
    <>
      <Button danger onClick={() => setAberto(true)}>Encerrar / rescindir</Button>
      <Modal
        open={aberto}
        title="Encerramento ou rescisão"
        okText="Confirmar"
        cancelText="Cancelar"
        onCancel={() => setAberto(false)}
        onOk={async () => {
          const v = await form.validateFields();
          onConfirm({ dataEfetiva: v.dataEfetiva.format('YYYY-MM-DD'), motivo: v.motivo ?? null });
          setAberto(false);
        }}
      >
        <Form form={form} layout="vertical" initialValues={{ dataEfetiva: dayjs() }}>
          <Form.Item
            name="dataEfetiva"
            label="Data efetiva da desocupação"
            rules={[{ required: true, message: 'Obrigatório' }]}
          >
            <DatePicker format="DD/MM/YYYY" placeholder="DD/MM/AAAA" style={{ width: '100%' }} />
          </Form.Item>
          <Form.Item name="motivo" label="Motivo (opcional)">
            <Input.TextArea rows={2} placeholder="Ex.: acordo entre as partes, mudança da locatária…" />
          </Form.Item>
          <Typography.Text type="secondary">
            Antes do fim da vigência → rescisão com multa (limitada aos aluguéis restantes). No fim natural → encerramento sem multa.
            Mensalidades futuras pendentes serão canceladas e o imóvel volta a Disponível.
          </Typography.Text>
        </Form>
      </Modal>
    </>
  );
}

function RenovarModal({
  dataFimAtual, onConfirm,
}: {
  dataFimAtual: string;
  onConfirm: (v: { novaDataFim: string; novoValorAluguel: number | null }) => void;
}) {
  const [aberto, setAberto] = useState(false);
  const [form] = Form.useForm();

  return (
    <>
      <Button onClick={() => setAberto(true)}>Renovar</Button>
      <Modal
        open={aberto}
        title="Renovação"
        okText="Renovar"
        cancelText="Cancelar"
        onCancel={() => setAberto(false)}
        onOk={async () => {
          const v = await form.validateFields();
          onConfirm({ novaDataFim: v.novaDataFim.format('YYYY-MM-DD'), novoValorAluguel: v.novoValorAluguel ?? null });
          setAberto(false);
        }}
      >
        <Form form={form} layout="vertical" initialValues={{ novaDataFim: dayjs(dataFimAtual).add(12, 'month') }}>
          <Form.Item name="novaDataFim" label="Nova data final" rules={[{ required: true, message: 'Obrigatório' }]}>
            <DatePicker format="DD/MM/YYYY" placeholder="DD/MM/AAAA" style={{ width: '100%' }} />
          </Form.Item>
          <Form.Item name="novoValorAluguel" label="Novo aluguel (opcional — atualiza pendentes)">
            <InputNumber min={0.01} precision={2} prefix="R$" style={{ width: '100%' }} />
          </Form.Item>
        </Form>
      </Modal>
    </>
  );
}

function ReajustarModal({ dataFim, onConfirm }: { dataFim: string; onConfirm: (v: { competencia: string; percentual: number }) => void }) {
  const [aberto, setAberto] = useState(false);
  const [form] = Form.useForm();
  const { message } = AntApp.useApp();
  const limite = dayjs(dataFim);
  const [sugerindo, setSugerindo] = useState(false);
  const [fonteIndice, setFonteIndice] = useState<string | null>(null);

  const sugerirIpca = async () => {
    setSugerindo(true);
    try {
      const indice = await IndicesApi.ipca();
      form.setFieldValue('percentual', indice.percentual);
      setFonteIndice(`${indice.referencia} — ${indice.fonte}`);
    } catch (e) {
      message.warning(apiError(e).title);
    } finally {
      setSugerindo(false);
    }
  };

  return (
    <>
      <Button onClick={() => setAberto(true)}>Reajustar</Button>
      <Modal
        open={aberto}
        title="Reajuste de aluguel"
        okText="Aplicar"
        cancelText="Cancelar"
        onCancel={() => setAberto(false)}
        onOk={async () => {
          const v = await form.validateFields();
          onConfirm({ competencia: v.competencia.format('YYYY-MM-DD'), percentual: v.percentual });
          setAberto(false);
        }}
      >
        <Form form={form} layout="vertical">
          <Form.Item
            name="competencia"
            label="Competência a partir da qual vale o novo valor"
            rules={[{ required: true, message: 'Obrigatório' }]}
          >
            <DatePicker picker="month" format="MM/YYYY" placeholder="MM/AAAA" style={{ width: '100%' }} disabledDate={(d) => d.isAfter(limite, 'month')} />
          </Form.Item>
          <Form.Item
            name="percentual"
            label="Percentual (%)"
            rules={[{ required: true, message: 'Obrigatório' }]}
            extra={fonteIndice ?? undefined}
          >
            <InputNumber min={0.01} max={50} precision={2} addonAfter="%" style={{ width: '100%' }} />
          </Form.Item>
          <Button type="link" style={{ paddingLeft: 0 }} loading={sugerindo} onClick={sugerirIpca}>
            Sugerir IPCA acumulado de 12 meses (IBGE)
          </Button>
          <Typography.Text type="secondary">
            Atualiza o aluguel do contrato e todas as mensalidades pendentes a partir da competência escolhida.
          </Typography.Text>
        </Form>
      </Modal>
    </>
  );
}
