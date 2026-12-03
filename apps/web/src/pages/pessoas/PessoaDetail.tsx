import { useState } from 'react';
import {
  App as AntApp, Button, Card, DatePicker, Descriptions, Modal,
  Radio, Select, Space, Tag, Upload, Typography,
} from 'antd';
import { DownloadOutlined, UploadOutlined } from '@ant-design/icons';
import type { UploadFile } from 'antd';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { DocumentosApi, PessoasApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { ChecklistItem, Documento, DocumentoStatus, DocumentoTipo } from '../../api/types';
import { DOC_STATUS, DOC_TIPO, docStatusColor, dt, dtHora, papeisLabel, TIPO_PESSOA } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import TabelaResponsiva from '../../components/TabelaResponsiva';

function AnaliseModal({
  documento, onClose,
}: {
  documento: Documento | null;
  onClose: () => void;
}) {
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [status, setStatus] = useState<DocumentoStatus>('aprovado');
  const [observacao, setObservacao] = useState('');

  const analisar = useMutation({
    mutationFn: () => DocumentosApi.analisar(documento!.id, status, observacao || null),
    onSuccess: (doc) => {
      message.success(`Documento ${DOC_STATUS[doc.status].toLowerCase()}.`);
      qc.invalidateQueries({ queryKey: ['pessoa'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      onClose();
    },
    onError: (e) => message.error(apiError(e).title),
  });

  return (
    <Modal
      open={!!documento}
      title={`Análise — ${documento ? DOC_TIPO[documento.tipo] : ''}`}
      onCancel={onClose}
      onOk={() => analisar.mutate()}
      confirmLoading={analisar.isPending}
      okText="Registrar análise"
    >
      {documento && (
        <Space direction="vertical" style={{ width: '100%' }}>
          <Typography.Text>Arquivo: <strong>{documento.nomeArquivoOriginal}</strong> ({Math.round(documento.tamanhoBytes / 1024)} KB)</Typography.Text>
          <Radio.Group value={status} onChange={(e) => setStatus(e.target.value)}>
            <Radio value="aprovado">Aprovar</Radio>
            <Radio value="rejeitado">Rejeitar</Radio>
          </Radio.Group>
          <Select
            value={observacao}
            onChange={setObservacao}
            style={{ width: '100%' }}
            placeholder="Observação (opcional)"
            allowClear
            options={[
              { value: 'Documento legível e válido.', label: 'Documento legível e válido.' },
              { value: 'Ilegível — reenviar em melhor qualidade.', label: 'Ilegível — reenviar em melhor qualidade.' },
              { value: 'Fora da validade — reenviar atualizado.', label: 'Fora da validade — reenviar atualizado.' },
              { value: 'Dados não conferem com o cadastro.', label: 'Dados não conferem com o cadastro.' },
            ]}
          />
        </Space>
      )}
    </Modal>
  );
}

function UploadModal({
  pessoaId, tipoInicial, onClose,
}: {
  pessoaId: number;
  tipoInicial: DocumentoTipo | null;
  onClose: () => void;
}) {
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const [tipo, setTipo] = useState<DocumentoTipo | undefined>(tipoInicial ?? undefined);
  const [validade, setValidade] = useState<string | null>(null);
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [fileList, setFileList] = useState<UploadFile[]>([]);

  const enviar = useMutation({
    mutationFn: () =>
      DocumentosApi.enviar(pessoaId, tipo!, validade, arquivo!).then(() => undefined),
    onSuccess: () => {
      message.success('Documento enviado para análise.');
      qc.invalidateQueries({ queryKey: ['pessoa'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      onClose();
    },
    onError: (e) => message.error(apiError(e).title),
  });

  return (
    <Modal
      open
      title="Enviar documento"
      onCancel={onClose}
      onOk={() => enviar.mutate()}
      confirmLoading={enviar.isPending}
      okText="Enviar"
      okButtonProps={{ disabled: !tipo || !arquivo }}
    >
      <Space direction="vertical" style={{ width: '100%' }} size="middle">
        <Select
          value={tipo}
          onChange={setTipo}
          style={{ width: '100%' }}
          placeholder="Tipo de documento"
          options={Object.entries(DOC_TIPO).map(([v, l]) => ({ value: v, label: l }))}
        />
        <DatePicker
          style={{ width: '100%' }}
          placeholder="Validade (comprovantes)"
          onChange={(d) => setValidade(d ? d.format('YYYY-MM-DD') : null)}
        />
        <Upload
          accept=".pdf,.jpg,.jpeg,.png"
          maxCount={1}
          fileList={fileList}
          beforeUpload={(f) => { setArquivo(f); setFileList([{ uid: '-1', name: f.name, status: 'done' }]); return false; }}
          onRemove={() => { setArquivo(null); setFileList([]); }}
        >
          <Button icon={<UploadOutlined />}>Selecionar arquivo (PDF/JPG/PNG, até 15 MB)</Button>
        </Upload>
      </Space>
    </Modal>
  );
}

export default function PessoaDetail() {
  const { id } = useParams<{ id: string }>();
  const { hasRole } = useAuth();
  const { message } = AntApp.useApp();
  const [analise, setAnalise] = useState<Documento | null>(null);
  const [uploadAberto, setUploadAberto] = useState(false);
  const [uploadTipo, setUploadTipo] = useState<DocumentoTipo | null>(null);

  const pessoaId = Number(id);
  const { data: pessoa } = useQuery({ queryKey: ['pessoa', pessoaId], queryFn: () => PessoasApi.obter(pessoaId) });
  const { data: checklist } = useQuery({ queryKey: ['pessoa', pessoaId, 'checklist'], queryFn: () => PessoasApi.checklist(pessoaId) });
  const { data: documentos } = useQuery({ queryKey: ['pessoa', pessoaId, 'documentos'], queryFn: () => PessoasApi.documentos(pessoaId) });

  const podeAnalisar = hasRole('Admin', 'Corretor');
  const baixarDoc = useMutation({
    mutationFn: (docId: number) => DocumentosApi.baixar(docId),
    onError: (e) => message.error(apiError(e).title),
  });

  if (!pessoa) return <Card loading />;

  const abrirUpload = (tipo: DocumentoTipo | null) => {
    setUploadTipo(tipo);
    setUploadAberto(true);
  };

  return (
    <Space direction="vertical" style={{ width: '100%' }} size="large">
      <Card
        title={
          <Space>
            {pessoa.nome}
            {papelTag(pessoa.papeis)}
            {pessoa.pendencias > 0 && <Tag color="red">{pessoa.pendencias} pendência(s) documental(is)</Tag>}
          </Space>
        }
        extra={podeAnalisar && <Button type="primary" icon={<UploadOutlined />} onClick={() => abrirUpload(null)}>Enviar documento</Button>}
      >
        <Descriptions size="small" column={{ xs: 1, md: 3 }}>
          <Descriptions.Item label="Tipo">{TIPO_PESSOA[pessoa.tipoPessoa]}</Descriptions.Item>
          <Descriptions.Item label="Documento">{pessoa.cpfCnpj ?? '—'}</Descriptions.Item>
          <Descriptions.Item label="RG">{pessoa.rg ?? '—'} {pessoa.orgaoEmissor ?? ''}</Descriptions.Item>
          <Descriptions.Item label="E-mail">{pessoa.email ?? '—'}</Descriptions.Item>
          <Descriptions.Item label="Telefone">{pessoa.telefone ?? '—'}</Descriptions.Item>
          <Descriptions.Item label="Profissão">{pessoa.profissao ?? '—'}</Descriptions.Item>
          <Descriptions.Item label="Endereço" span={3}>
            {pessoa.enderecoLogradouro
              ? `${pessoa.enderecoLogradouro}, ${pessoa.enderecoNumero ?? 's/n'}${pessoa.enderecoComplemento ? ` — ${pessoa.enderecoComplemento}` : ''}, ${pessoa.enderecoBairro ?? ''}, ${pessoa.enderecoCidade ?? ''}/${pessoa.enderecoUf ?? ''} — CEP ${pessoa.enderecoCep ?? ''}`
              : '—'}
          </Descriptions.Item>
          {pessoa.observacoes && <Descriptions.Item label="Observações" span={3}>{pessoa.observacoes}</Descriptions.Item>}
        </Descriptions>
      </Card>

      {checklist && (
        <Card
          title="Análise cadastral — checklist"
          size="small"
          extra={<Typography.Text type="secondary">RG ou CNH: um dos dois basta para identificação</Typography.Text>}
        >
          <TabelaResponsiva
            rowKey="tipo"
            dados={checklist.itens}
            tituloCartao={(r) => (
              <Space size={6} wrap>
                <span>{DOC_TIPO[r.tipo]}</span>
                {r.exigido && <Tag>exigido</Tag>}
              </Space>
            )}
            colunas={[
              {
                title: 'Documento', dataIndex: 'tipo',
                render: (t: DocumentoTipo, r) => (
                  <Space>
                    {DOC_TIPO[t]}
                    {r.exigido && <Tag>exigido</Tag>}
                  </Space>
                ),
              },
              {
                title: 'Situação', dataIndex: 'status',
                render: (s: DocumentoStatus | null) =>
                  s ? <Tag color={docStatusColor(s)}>{DOC_STATUS[s]}</Tag> : <Tag>nenhum envio</Tag>,
              },
              { title: 'Validade', dataIndex: 'validade', render: (v: string | null) => (v ? dt(v) : '—') },
              {
                title: 'Pendente', dataIndex: 'pendente',
                render: (p: boolean) => (p ? <Tag color="red">bloqueia contrato</Tag> : <Tag color="green">OK</Tag>),
              },
              {
                title: 'Ações',
                render: (_: unknown, r: ChecklistItem) => (
                  <Space>
                    <a onClick={() => abrirUpload(r.tipo)}>enviar novo</a>
                    {r.documentoId && (
                      <a onClick={() => baixarDoc.mutate(r.documentoId!)}>abrir</a>
                    )}
                  </Space>
                ),
              },
            ]}
          />
        </Card>
      )}

      <Card title="Histórico de documentos" size="small">
        <TabelaResponsiva
          rowKey="id"
          dados={documentos ?? []}
          tituloCartao={(d) => (
            <Space size={6} wrap>
              <span>{DOC_TIPO[d.tipo]}</span>
              <Tag color={docStatusColor(d.status)}>{DOC_STATUS[d.status]}</Tag>
            </Space>
          )}
          colunas={[
            { title: 'Tipo', dataIndex: 'tipo', render: (t: DocumentoTipo) => DOC_TIPO[t] },
            { title: 'Status', dataIndex: 'status', render: (s: DocumentoStatus) => <Tag color={docStatusColor(s)}>{DOC_STATUS[s]}</Tag> },
            { title: 'Arquivo', dataIndex: 'nomeArquivoOriginal' },
            { title: 'Enviado', dataIndex: 'enviadoEm', render: dtHora },
            { title: 'Analisado', dataIndex: 'analisadoEm', render: (v, r) => (v ? `${dtHora(v)} — ${r.analisadoPorNome ?? ''}` : '—') },
            { title: 'Validade', dataIndex: 'validade', render: (v: string | null) => (v ? dt(v) : '—') },
            {
              title: 'Ações',
              render: (_: unknown, d: Documento) => (
                <Space>
                  <a onClick={() => baixarDoc.mutate(d.id)}><DownloadOutlined /> abrir</a>
                  {podeAnalisar && d.status !== 'aprovado' && <a onClick={() => setAnalise(d)}>analisar</a>}
                </Space>
              ),
            },
          ]}
        />
      </Card>

      <AnaliseModal documento={analise} onClose={() => setAnalise(null)} />
      {uploadAberto && (
        <UploadModal pessoaId={pessoaId} tipoInicial={uploadTipo} onClose={() => setUploadAberto(false)} />
      )}
    </Space>
  );
}

function papelTag(papeis: string) {
  return <Tag color="blue">{papeisLabel(papeis)}</Tag>;
}
