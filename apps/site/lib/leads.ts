// Shared validation between the form (client) and the /api/leads Route Handler.
// Rules aligned with LeadService.CriarAsync and LeadConfiguration (API).

export interface Lead {
  nome: string;
  email?: string;
  telefone?: string;
  mensagem?: string;
  imovelId?: number;
}

export type ResultadoValidacao = { ok: true; lead: Lead } | { ok: false; erro: string };

const MAX_ID = 2_147_483_647;
const TIMEOUT_MS = 10_000;

function emailValido(email: string): boolean {
  if (/\s/.test(email)) return false;
  const partes = email.split('@');
  if (partes.length !== 2 || !partes[0] || !partes[1]) return false;
  const rotulos = partes[1].split('.');
  return rotulos.length >= 2 && rotulos.every((rotulo) => rotulo.length > 0);
}

function texto(valor: unknown): string {
  return typeof valor === 'string' ? valor.trim() : '';
}

function opcional(valor: unknown): string | undefined {
  return texto(valor) || undefined;
}

export function validarLead(entrada: unknown): ResultadoValidacao {
  if (!entrada || typeof entrada !== 'object') {
    return { ok: false, erro: 'Dados do contato inválidos.' };
  }
  const bruto = entrada as Record<string, unknown>;
  const nome = texto(bruto.nome);
  const email = opcional(bruto.email)?.toLowerCase();
  const telefone = opcional(bruto.telefone);
  const mensagem = opcional(bruto.mensagem);

  if (!nome) return { ok: false, erro: 'Informe seu nome.' };
  if (nome.length > 150) return { ok: false, erro: 'O nome deve ter no máximo 150 caracteres.' };
  if (!email && !telefone) return { ok: false, erro: 'Informe e-mail ou telefone para que possamos retornar.' };
  if (email && (email.length > 200 || !emailValido(email))) return { ok: false, erro: 'Informe um e-mail válido.' };
  if (telefone && telefone.length > 30) return { ok: false, erro: 'O telefone deve ter no máximo 30 caracteres.' };
  if (mensagem && mensagem.length > 4000) return { ok: false, erro: 'A mensagem deve ter no máximo 4000 caracteres.' };

  let imovelId: number | undefined;
  if (bruto.imovelId !== undefined && bruto.imovelId !== null && bruto.imovelId !== '') {
    if (
      typeof bruto.imovelId !== 'number' ||
      !Number.isSafeInteger(bruto.imovelId) ||
      bruto.imovelId <= 0 ||
      bruto.imovelId > MAX_ID
    ) {
      return { ok: false, erro: 'Imóvel inválido.' };
    }
    imovelId = bruto.imovelId;
  }

  return { ok: true, lead: { nome, email, telefone, mensagem, imovelId } };
}

export async function enviarLead(entrada: unknown): Promise<{ ok: boolean; erro?: string }> {
  const validacao = validarLead(entrada);
  if (!validacao.ok) return { ok: false, erro: validacao.erro };
  try {
    const resposta = await fetch('/api/leads', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(validacao.lead),
      signal: AbortSignal.timeout(TIMEOUT_MS),
    });
    const corpo = (await resposta.json().catch(() => null)) as { erro?: string } | null;
    if (resposta.ok) return { ok: true };
    return { ok: false, erro: corpo?.erro ?? 'Não foi possível enviar agora. Tente de novo.' };
  } catch {
    return { ok: false, erro: 'Serviço indisponível. Tente novamente em instantes.' };
  }
}
