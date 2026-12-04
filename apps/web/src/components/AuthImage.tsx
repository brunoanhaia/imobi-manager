import { useEffect, useState } from 'react';
import { ImoveisApi } from '../api/endpoints';

/** Imagem carregada via axios (Bearer token) — <img src> não envia headers. */
export default function AuthImage({ fotoId, style, alt }: { fotoId: number; style?: React.CSSProperties; alt?: string }) {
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
  return <img src={url} style={style} alt={alt ?? 'Foto do imóvel'} />;
}
