import { useState } from 'react';
import { App as AntApp, Button, Card, Descriptions, Image, Popconfirm, Space, Tag, Typography, Upload } from 'antd';
import { StarOutlined, UploadOutlined } from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { ImoveisApi } from '../../api/endpoints';
import { apiError } from '../../api/client';
import type { Foto } from '../../api/types';
import { brl, STATUS_IMOVEL, TIPO_IMOVEL, dt } from '../../utils/format';
import { useAuth } from '../../auth/AuthContext';
import AuthImage from '../../components/AuthImage';

const statusColor: Record<string, string> = {
  disponivel: 'green', locado: 'blue', reservado: 'gold', inativo: 'default',
};

export default function ImovelDetail() {
  const { id } = useParams<{ id: string }>();
  const { hasRole } = useAuth();
  const { message } = AntApp.useApp();
  const qc = useQueryClient();
  const imovelId = Number(id);
  const [arquivos, setArquivos] = useState<File[]>([]);

  const { data: imovel } = useQuery({ queryKey: ['imovel', imovelId], queryFn: () => ImoveisApi.obter(imovelId) });

  const uploadFotos = useMutation({
    mutationFn: () => ImoveisApi.adicionarFotos(imovelId, arquivos),
    onSuccess: () => {
      message.success('Fotos enviadas.');
      setArquivos([]);
      qc.invalidateQueries({ queryKey: ['imovel', imovelId] });
    },
    onError: (e) => message.error(apiError(e).title),
  });

  const definirCapa = useMutation({
    mutationFn: (fotoId: number) => ImoveisApi.definirCapa(imovelId, fotoId),
    onSuccess: () => { message.success('Capa definida.'); qc.invalidateQueries({ queryKey: ['imovel', imovelId] }); },
    onError: (e) => message.error(apiError(e).title),
  });

  const removerFoto = useMutation({
    mutationFn: (fotoId: number) => ImoveisApi.removerFoto(imovelId, fotoId),
    onSuccess: () => { message.success('Foto removida.'); qc.invalidateQueries({ queryKey: ['imovel', imovelId] }); },
    onError: (e) => message.error(apiError(e).title),
  });

  if (!imovel) return <Card loading />;

  const podeEditar = hasRole('Admin', 'Corretor');

  return (
    <Space direction="vertical" style={{ width: '100%' }} size="large">
      <Card
        title={
          <Space>
            {imovel.codigo} — {imovel.logradouro}, {imovel.numero}
            <Tag color={statusColor[imovel.status]}>{STATUS_IMOVEL[imovel.status]}</Tag>
          </Space>
        }
      >
        <Descriptions size="small" column={{ xs: 1, md: 3 }}>
          <Descriptions.Item label="Tipo">{TIPO_IMOVEL[imovel.tipoImovel]}</Descriptions.Item>
          <Descriptions.Item label="Proprietário">{imovel.proprietario.nome}</Descriptions.Item>
          <Descriptions.Item label="Condomínio">{imovel.condominioNome ?? '—'}</Descriptions.Item>
          <Descriptions.Item label="Bairro/Cidade">{imovel.bairro} — {imovel.cidade}/{imovel.uf}</Descriptions.Item>
          <Descriptions.Item label="CEP">{imovel.cep}</Descriptions.Item>
          <Descriptions.Item label="Complemento">{imovel.complemento ?? '—'}</Descriptions.Item>
          <Descriptions.Item label="Quartos">{imovel.quartos}</Descriptions.Item>
          <Descriptions.Item label="Banheiros">{imovel.banheiros}</Descriptions.Item>
          <Descriptions.Item label="Vagas">{imovel.vagas}</Descriptions.Item>
          <Descriptions.Item label="Área útil/total">{imovel.areaUtil ?? '—'} / {imovel.areaTotal ?? '—'} m²</Descriptions.Item>
          <Descriptions.Item label="Aluguel">{brl(imovel.valorAluguel)}</Descriptions.Item>
          <Descriptions.Item label="Condomínio">{brl(imovel.valorCondominio)}</Descriptions.Item>
          <Descriptions.Item label="IPTU">{brl(imovel.valorIptu)}</Descriptions.Item>
          <Descriptions.Item label="Taxa adm.">{imovel.taxaAdministracaoPercentual}%</Descriptions.Item>
          <Descriptions.Item label="Cadastrado em">{dt(imovel.criadoEm)}</Descriptions.Item>
          {imovel.descricao && <Descriptions.Item label="Descrição" span={3}>{imovel.descricao}</Descriptions.Item>}
          {imovel.observacoesInternas && (
            <Descriptions.Item label="Observações internas" span={3}><Typography.Text type="secondary">{imovel.observacoesInternas}</Typography.Text></Descriptions.Item>
          )}
        </Descriptions>
      </Card>

      <Card
        title="Fotos"
        size="small"
        extra={
          podeEditar && (
            <Space>
              <Upload
                accept="image/*"
                capture="environment"
                multiple
                showUploadList={false}
                beforeUpload={(f) => { setArquivos((prev) => [...prev, f]); return false; }}
              >
                <Button icon={<UploadOutlined />}>Adicionar fotos (câmera ou galeria)</Button>
              </Upload>
              {arquivos.length > 0 && (
                <Button type="primary" onClick={() => uploadFotos.mutate()} loading={uploadFotos.isPending}>
                  Enviar {arquivos.length} arquivo(s)
                </Button>
              )}
            </Space>
          )
        }
      >
        {arquivos.length > 0 && (
          <Typography.Paragraph type="secondary" style={{ fontSize: 12 }}>
            Pendentes: {arquivos.map((a) => a.name).join(', ')}
          </Typography.Paragraph>
        )}
        <Image.PreviewGroup>
          <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap' }}>
            {imovel.fotos.map((f: Foto) => (
              <div key={f.id} style={{ width: 200 }}>
                <div style={{ position: 'relative' }}>
                  <AuthImage fotoId={f.id} style={{ width: 200, height: 140, objectFit: 'cover', borderRadius: 4 }} />
                  {f.capa && <Tag color="gold" style={{ position: 'absolute', top: 4, left: 4 }}>capa</Tag>}
                </div>
                {podeEditar && (
                  <Space style={{ marginTop: 4 }}>
                    {!f.capa && <a onClick={() => definirCapa.mutate(f.id)}><StarOutlined /> definir capa</a>}
                    <Popconfirm title="Remover esta foto?" onConfirm={() => removerFoto.mutate(f.id)}>
                      <Typography.Text type="danger" style={{ cursor: 'pointer', fontSize: 12 }}>remover</Typography.Text>
                    </Popconfirm>
                  </Space>
                )}
              </div>
            ))}
          </div>
        </Image.PreviewGroup>
      </Card>
    </Space>
  );
}
