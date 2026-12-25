'use client';

import { useRef, useState } from 'react';
import { enviarLead } from '@/lib/leads';

interface Props {
  imovelId: number;
}

export default function FormContato({ imovelId }: Props) {
  const [nome, setNome] = useState('');
  const [email, setEmail] = useState('');
  const [telefone, setTelefone] = useState('');
  const [mensagem, setMensagem] = useState('');
  const [estado, setEstado] = useState<'parado' | 'enviando' | 'ok' | 'erro'>('parado');
  const [erro, setErro] = useState<string | null>(null);
  // Lock síncrono: o estado do React só atualiza no próximo render, então dois
  // cliques rápidos enviariam dois leads sem esta guarda.
  const enviandoRef = useRef(false);

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (enviandoRef.current) return;
    enviandoRef.current = true;
    setEstado('enviando');
    setErro(null);
    const resultado = await enviarLead({ nome, email, telefone, mensagem, imovelId });
    if (resultado.ok) {
      setEstado('ok');
      return;
    }
    enviandoRef.current = false;
    setEstado('erro');
    setErro(resultado.erro ?? 'Tente novamente.');
  };

  if (estado === 'ok') {
    return (
      <div>
        <p className="sucesso" role="status">
          Recebemos seu contato! Um corretor entrará em contato em breve.
        </p>
      </div>
    );
  }

  return (
    <form onSubmit={onSubmit}>
      <input
        required
        type="text"
        name="nome"
        autoComplete="name"
        enterKeyHint="next"
        maxLength={150}
        placeholder="Seu nome"
        value={nome}
        onChange={(e) => setNome(e.target.value)}
        aria-label="Seu nome"
      />
      <input
        type="email"
        name="email"
        autoComplete="email"
        inputMode="email"
        enterKeyHint="next"
        maxLength={200}
        placeholder="E-mail"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        aria-label="E-mail"
      />
      <input
        type="tel"
        name="telefone"
        autoComplete="tel"
        inputMode="tel"
        enterKeyHint="next"
        maxLength={30}
        placeholder="Telefone (WhatsApp)"
        value={telefone}
        onChange={(e) => setTelefone(e.target.value)}
        aria-label="Telefone"
      />
      <textarea
        rows={3}
        name="mensagem"
        enterKeyHint="send"
        maxLength={4000}
        placeholder="Mensagem (opcional): quando quer visitar?"
        value={mensagem}
        onChange={(e) => setMensagem(e.target.value)}
        aria-label="Mensagem"
      />
      <button className="btn" type="submit" disabled={estado === 'enviando'}>
        {estado === 'enviando' ? 'Enviando…' : 'Tenho interesse'}
      </button>
      {estado === 'erro' && <p className="erro" role="alert">{erro}</p>}
      <p style={{ fontSize: 12, color: 'var(--texto-suave)', margin: 0 }}>
        Informe e-mail ou telefone para podermos retornar.
      </p>
    </form>
  );
}
