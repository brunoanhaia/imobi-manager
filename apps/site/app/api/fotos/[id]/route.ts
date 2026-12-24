import { BASE, cabecalhosPublicos } from '@/lib/api';

// Proxy server-side da foto pública: o token da API nunca chega ao navegador.
export async function GET(_req: Request, { params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  if (!/^\d+$/.test(id)) return new Response(null, { status: 400 });

  try {
    const res = await fetch(`${BASE}/api/publica/v1/fotos/${id}`, {
      headers: cabecalhosPublicos(),
      next: { revalidate: 300 },
    });
    if (!res.ok) return new Response(null, { status: res.status === 404 ? 404 : 502 });
    return new Response(res.body, {
      status: 200,
      headers: {
        'Content-Type': res.headers.get('content-type') ?? 'application/octet-stream',
        'Cache-Control': 'public, max-age=300, stale-while-revalidate=600',
      },
    });
  } catch {
    return new Response(null, { status: 503 });
  }
}
