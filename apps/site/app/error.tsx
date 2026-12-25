'use client';

import { useEffect } from 'react';

export default function ErrorPage({ error, reset }: { readonly error: Error & { readonly digest?: string }; readonly reset: () => void }) {
  useEffect(() => {
    console.error('[site] render error', error);
  }, [error]);

  return (
    <main className="container" style={{ padding: '48px 16px' }}>
      <h1>Não foi possível carregar esta página</h1>
      <p>O site está com dificuldade para falar com o serviço de imóveis. Tente novamente em instantes.</p>
      <button className="btn" type="button" onClick={reset}>Tentar novamente</button>
    </main>
  );
}
