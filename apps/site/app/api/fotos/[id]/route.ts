// Proxy same-origin das fotos públicas: o navegador não recebe o token da API.
import { NextResponse } from 'next/server';
import { cabecalhoApiPublica, urlApiPublica } from '@/lib/api';

const MAX_ID = 2_147_483_647;

export async function GET(_request: Request, { params }: { params: Promise<{ id: string }> }) {
  const { id: idBruto } = await params;
  if (!/^[1-9]\d*$/.test(idBruto)) {
    return NextResponse.json({ erro: 'Foto inválida.' }, { status: 400 });
  }
  const id = Number(idBruto);
  if (!Number.isSafeInteger(id) || id > MAX_ID) {
    return NextResponse.json({ erro: 'Foto inválida.' }, { status: 400 });
  }

  let cabecalhos: Record<string, string>;
  try {
    cabecalhos = cabecalhoApiPublica();
  } catch (erro) {
    console.error(`[site] GET /api/fotos/${id}: token público ausente`, erro);
    return NextResponse.json({ erro: 'Foto indisponível.' }, { status: 503 });
  }

  let resposta: Response;
  try {
    resposta = await fetch(urlApiPublica(`/fotos/${id}`), {
      headers: cabecalhos,
      signal: AbortSignal.timeout(10_000),
    });
  } catch (erro) {
    console.error(`[site] GET /api/fotos/${id}: falha ao chamar a API`, erro);
    return NextResponse.json({ erro: 'Foto indisponível.' }, { status: 503 });
  }

  if (resposta.status === 404) {
    return NextResponse.json({ erro: 'Foto não encontrada.' }, { status: 404 });
  }
  if (!resposta.ok) {
    console.error(`[site] GET /api/fotos/${id}: API respondeu ${resposta.status}`);
    return NextResponse.json({ erro: 'Foto indisponível.' }, { status: 502 });
  }
  const contentType = resposta.headers.get('content-type') ?? '';
  if (!contentType.startsWith('image/')) {
    console.error(`[site] GET /api/fotos/${id}: content-type inesperado "${contentType}"`);
    return NextResponse.json({ erro: 'Foto indisponível.' }, { status: 502 });
  }

  return new NextResponse(resposta.body, {
    status: 200,
    headers: {
      'Content-Type': contentType,
      'Cache-Control': 'public, max-age=300, stale-while-revalidate=600',
    },
  });
}
