import { useEffect, useState } from 'react';
import { Image } from 'antd';
import { ImoveisApi } from '../api/endpoints';

/** Imagem carregada via axios (Bearer token) — <img src> não envia headers. */
export default function AuthImage({ fotoId, style }: { fotoId: number; style?: React.CSSProperties }) {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    let objectUrl: string | null = null;
    let ativo = true;
    ImoveisApi.foto(fotoId).then((blob: Blob) => {
      if (!ativo) return;
      objectUrl = URL.createObjectURL(blob);
      setUrl(objectUrl);
    });
    return () => {
      ativo = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [fotoId]);

  if (!url) {
    return <div style={{ ...style, background: '#f0f0f0', display: 'flex', alignItems: 'center', justifyContent: 'center', color: '#999', fontSize: 12 }}>carregando…</div>;
  }
  return <Image src={url} style={style} />;
}
