'use client';

import { useState } from 'react';
import { enviarLead } from '@/lib/api';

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

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setEstado('enviando');
    setErro(null);
    const resultado = await enviarLead({
      nome,
      email: email || undefined,
      telefone: telefone || undefined,
      mensagem: mensagem || undefined,
      imovelId,
    });
    if (resultado.ok) {
      setEstado('ok');
    } else {
      setEstado('erro');
      setErro(resultado.erro ?? 'Tente novamente.');
    }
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
        placeholder="Seu nome"
        value={nome}
        onChange={(e) => setNome(e.target.value)}
        aria-label="Seu nome"
      />
      <input
        type="email"
        placeholder="E-mail"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        aria-label="E-mail"
      />
      <input
        type="tel"
        placeholder="Telefone (WhatsApp)"
        value={telefone}
        onChange={(e) => setTelefone(e.target.value)}
        aria-label="Telefone"
      />
      <textarea
        rows={3}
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
