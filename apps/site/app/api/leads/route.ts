// Same-origin leads proxy: validates on the site server and forwards to the public API.
import { NextResponse } from 'next/server';
import { cabecalhoApiPublica, urlApiPublica } from '@/lib/api';
import { validarLead } from '@/lib/leads';

export async function POST(request: Request) {
  let corpo: unknown;
  try {
    corpo = await request.json();
  } catch {
    return NextResponse.json({ ok: false, erro: 'Dados do contato inválidos.' }, { status: 400 });
  }
  const validacao = validarLead(corpo);
  if (!validacao.ok) {
    return NextResponse.json({ ok: false, erro: validacao.erro }, { status: 400 });
  }

  let cabecalhos: Record<string, string>;
  try {
    cabecalhos = cabecalhoApiPublica();
  } catch (error_) {
    console.error('[site] POST /api/leads: missing public token', error_);
    return NextResponse.json(
      { ok: false, erro: 'Serviço indisponível. Tente novamente em instantes.' },
      { status: 503 }
    );
  }

  let resposta: Response;
  try {
    resposta = await fetch(urlApiPublica('/leads'), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', ...cabecalhos },
      body: JSON.stringify(validacao.lead),
      signal: AbortSignal.timeout(10_000),
    });
  } catch (error_) {
    console.error('[site] POST /api/leads: API request failed', error_);
    return NextResponse.json(
      { ok: false, erro: 'Serviço indisponível. Tente novamente em instantes.' },
      { status: 503 }
    );
  }

  if (resposta.ok) return NextResponse.json({ ok: true }, { status: 201 });

  if (resposta.status === 429) {
    console.warn('[site] POST /api/leads: API rate limit exceeded (429)');
    return NextResponse.json(
      { ok: false, erro: 'Muitas tentativas em pouco tempo. Aguarde um minuto e tente novamente.' },
      { status: 429 }
    );
  }

  const problema = (await resposta.json().catch(() => null)) as { title?: string; detail?: string } | null;
  const mensagem = problema?.title ?? problema?.detail ?? 'Não foi possível enviar agora. Tente novamente.';
  console.error(`[site] POST /api/leads: API responded ${resposta.status}: ${mensagem}`);
  const status = resposta.status === 400 || resposta.status === 422 ? 400 : 502;
  return NextResponse.json({ ok: false, erro: mensagem }, { status });
}
