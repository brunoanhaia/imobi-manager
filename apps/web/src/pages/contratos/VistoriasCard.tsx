import { useState } from 'react';
import {
  App as AntApp, Button, Card, Col, DatePicker, Form, Input, Modal,
  Popconfirm, Radio, Row, Space, Tag, Upload,
} from 'antd';
import { CameraOutlined, PlusOutlined } from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { VistoriasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Vistoria, VistoriaTipo } from '../../api/types';
import { dt, dtHora } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';

interface VistoriaFormValues {
  tipo: VistoriaTipo;
  data: dayjs.Dayjs;
  observacoesGerais?: string;
  acompanhanteLocatario?: string;
  itens: { comodo: string; descricao: string }[];
}

export default function VistoriasCard({ contratoId }: { contratoId: number }) {
  const { hasRole } = useAuth();
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [modalAberto, setModalAberto] = useState(false);
  const [arquivosPendentes, setArquivosPendentes] = useState<Record<number, File[]>>({});
  const [form] = Form.useForm<VistoriaFormValues>();

  const { data: vistorias } = useQuery({
    queryKey: ['vistorias', contratoId],
    queryFn: () => VistoriasApi.listar(contratoId),
  });

  const criar = useMutation({
    mutationFn: (v: VistoriaFormValues) =>
      VistoriasApi.criar(contratoId, {
        tipo: v.tipo,
        data: v.data.format('YYYY-MM-DD'),
        observacoesGerais: v.observacoesGerais || null,
        acompanhanteLocatario: v.acompanhanteLocatario || null,
        itens: v.itens,
      }),
    onSuccess: () => {
      message.success('Vistoria agendada com laudo prévio.');
      qc.invalidateQueries({ queryKey: ['vistorias', contratoId] });
      setModalAberto(false);
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const realizar = useMutation({
    mutationFn: (v: Vistoria) => VistoriasApi.realizar(v.id, {}),
    onSuccess: () => {
      message.success('Vistoria registrada como realizada.');
      qc.invalidateQueries({ queryKey: ['vistorias', contratoId] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const enviarFotos = useMutation({
    mutationFn: (v: { vistoriaId: number; arquivos: File[] }) =>
      VistoriasApi.adicionarFotos(v.vistoriaId, v.arquivos),
    onSuccess: () => {
      message.success('Fotos anexadas ao laudo.');
      setArquivosPendentes({});
      qc.invalidateQueries({ queryKey: ['vistorias', contratoId] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const podeGerir = hasRole('Admin', 'Corretor');

  return (
    <Card
      title="Vistorias de entrada/saída"
      size="small"
      extra={
        podeGerir && (
          <Button
            type="primary" icon={<PlusOutlined />}
            onClick={() => { form.resetFields(); setModalAberto(true); }}
          >
            Agendar vistoria
          </Button>
        )
      }
    >
      <TabelaResponsiva
        rowKey="id"
        dados={vistorias ?? []}
        vazio="Nenhuma vistoria registrada."
        tituloCartao={(v) => (
          <Space size={6} wrap>
            <Tag color={v.tipo === 'entrada' ? 'blue' : 'red'}>{v.tipo === 'entrada' ? 'Entrada' : 'Saída'}</Tag>
            <span>{dt(v.data)}</span>
            <Tag color={v.status === 'realizada' ? 'green' : 'gold'}>
              {v.status === 'realizada' ? `realizada ${dtHora(v.realizadaEm)}` : 'agendada'}
            </Tag>
          </Space>
        )}
        colunas={[
          {
            title: 'Tipo', dataIndex: 'tipo',
            render: (t: VistoriaTipo) => <Tag color={t === 'entrada' ? 'blue' : 'red'}>{t === 'entrada' ? 'Entrada' : 'Saída'}</Tag>,
          },
          { title: 'Data', dataIndex: 'data', render: dt },
          {
            title: 'Status', dataIndex: 'status',
            render: (s: string, v) => (
              <Tag color={s === 'realizada' ? 'green' : 'gold'}>
                {s === 'realizada' ? `realizada ${dtHora(v.realizadaEm)}` : 'agendada'}
              </Tag>
            ),
          },
          {
            title: 'Laudo', render: (_: unknown, v: Vistoria) => (
              <span>
                {v.itens.length} ambiente(s) · {v.fotos.length} foto(s)
                {v.observacoesGerais ? ' · obs.' : ''}
              </span>
            ),
          },
          ...(podeGerir
            ? [{
                title: 'Ações',
                render: (_: unknown, v: Vistoria) => (
                  <Space wrap>
                    <a onClick={() => VistoriasApi.laudo(v)}>laudo PDF</a>
                    {v.status === 'agendada' && (
                      <Popconfirm title="Marcar como realizada?" onConfirm={() => realizar.mutate(v)}>
                        <TypographyLink>realizada</TypographyLink>
                      </Popconfirm>
                    )}
                    <Upload
                      accept="image/*"
                      capture="environment"
                      multiple
                      showUploadList={false}
                      beforeUpload={(f) => {
                        setArquivosPendentes((prev) => ({ ...prev, [v.id]: [...(prev[v.id] ?? []), f] }));
                        return false;
                      }}
                    >
                      <a><CameraOutlined /> fotos</a>
                    </Upload>
                    {(arquivosPendentes[v.id]?.length ?? 0) > 0 && (
                      <a onClick={() => enviarFotos.mutate({ vistoriaId: v.id, arquivos: arquivosPendentes[v.id] })}>
                        enviar {arquivosPendentes[v.id].length}
                      </a>
                    )}
                  </Space>
                ),
              }]
            : [{
                title: 'Laudo PDF',
                render: (_: unknown, v: Vistoria) => <a onClick={() => VistoriasApi.laudo(v)}>laudo PDF</a>,
              }]),
        ]}
      />

      <Modal
        open={modalAberto}
        title="Agendar vistoria"
        okText="Agendar"
        cancelText="Cancelar"
        onCancel={() => setModalAberto(false)}
        onOk={() => form.submit()}
        confirmLoading={criar.isPending}
      >
        <Form
          form={form}
          layout="vertical"
          onFinish={(v) => criar.mutate(v)}
          initialValues={{ tipo: 'entrada', data: dayjs(), itens: [{ comodo: 'Sala', descricao: '' }] }}
        >
          <Space size="large" wrap style={{ display: 'flex' }}>
            <Form.Item name="tipo" label="Tipo" rules={[{ required: true }]}>
              <Radio.Group>
                <Radio value="entrada">Entrada</Radio>
                <Radio value="saida">Saída</Radio>
              </Radio.Group>
            </Form.Item>
            <Form.Item name="data" label="Data" rules={[{ required: true, message: 'Obrigatório' }]}>
              <DatePicker format="DD/MM/YYYY" placeholder="DD/MM/AAAA" style={{ width: '100%' }} />
            </Form.Item>
          </Space>
          <Form.Item name="acompanhanteLocatario" label="Acompanhante (locatário)">
            <Input placeholder="Quem acompanha a vistoria" />
          </Form.Item>
          <Form.Item name="observacoesGerais" label="Observações gerais">
            <Input.TextArea rows={2} />
          </Form.Item>
          <TypographyBold>Ambientes do laudo</TypographyBold>
          <Form.List name="itens">
            {(campos, { add, remove }) => (
              <>
                {campos.map((campo, indice) => (
                  <Row key={campo.key} gutter={8} style={{ marginBottom: 8 }}>
                    <Col xs={24} sm={7}>
                      <Form.Item
                        name={[campo.name, 'comodo']}
                        rules={[{ required: true, message: 'Cômodo' }]}
                        style={{ marginBottom: 0 }}
                      >
                        <Input placeholder="Cômodo (ex.: Sala)" />
                      </Form.Item>
                    </Col>
                    <Col xs={24} sm={14}>
                      <Form.Item
                        name={[campo.name, 'descricao']}
                        rules={[{ required: true, message: 'Descreva o estado' }]}
                        style={{ marginBottom: 0 }}
                      >
                        <Input placeholder="Estado / observações" />
                      </Form.Item>
                    </Col>
                    <Col xs={24} sm={3}>
                      {indice > 0 && <a onClick={() => remove(campo.name)} style={{ color: '#dc2626' }}>remover</a>}
                    </Col>
                  </Row>
                ))}
                <Button type="dashed" block onClick={() => add({ comodo: '', descricao: '' })}>
                  + Adicionar ambiente
                </Button>
              </>
            )}
          </Form.List>
        </Form>
      </Modal>
    </Card>
  );
}

function TypographyLink({ children }: { children: React.ReactNode }) {
  return <span style={{ color: '#1d4ed8', cursor: 'pointer' }}>{children}</span>;
}

function TypographyBold({ children }: { children: React.ReactNode }) {
  return <span style={{ fontWeight: 600, display: 'block', margin: '4px 0 8px' }}>{children}</span>;
}
