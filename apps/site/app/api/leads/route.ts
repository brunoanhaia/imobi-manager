import { BASE, cabecalhosPublicos } from '@/lib/api';

// Proxy server-side do formulário de contato: envia o lead à API com o token no header.
export async function POST(req: Request) {
  let dados: unknown;
  try {
    dados = await req.json();
  } catch {
    return Response.json({ ok: false, erro: 'Requisição inválida.' }, { status: 400 });
  }

  try {
    const res = await fetch(`${BASE}/api/publica/v1/leads`, {
      method: 'POST',
      headers: { ...cabecalhosPublicos(), 'Content-Type': 'application/json' },
      body: JSON.stringify(dados),
    });
    if (res.ok) return Response.json({ ok: true });

    const problema = (await res.json().catch(() => ({}))) as { title?: string };
    return Response.json(
      { ok: false, erro: problema.title ?? 'Não foi possível enviar agora. Tente de novo.' },
      { status: res.status }
    );
  } catch {
    return Response.json(
      { ok: false, erro: 'Serviço indisponível. Tente novamente em instantes.' },
      { status: 503 }
    );
  }
}
