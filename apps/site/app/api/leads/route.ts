// Proxy same-origin de leads: valida no servidor do site e encaminha à API pública.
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
  } catch (erro) {
    console.error('[site] POST /api/leads: token público ausente', erro);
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
  } catch (erro) {
    console.error('[site] POST /api/leads: falha ao chamar a API', erro);
    return NextResponse.json(
      { ok: false, erro: 'Serviço indisponível. Tente novamente em instantes.' },
      { status: 503 }
    );
  }

  if (resposta.ok) return NextResponse.json({ ok: true }, { status: 201 });

  const problema = (await resposta.json().catch(() => null)) as { title?: string; detail?: string } | null;
  const mensagem = problema?.title ?? problema?.detail ?? 'Não foi possível enviar agora. Tente novamente.';
  console.error(`[site] POST /api/leads: API respondeu ${resposta.status}: ${mensagem}`);
  const status = resposta.status === 400 || resposta.status === 422 ? 400 : 502;
  return NextResponse.json({ ok: false, erro: mensagem }, { status });
}
