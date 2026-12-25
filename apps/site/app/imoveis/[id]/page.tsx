import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { brl, FINALIDADE_LABEL, fotoUrl, obterImovel, TIPO_LABEL } from '@/lib/api';
import { getSiteConfig } from '@/lib/site';
import FormContato from './FormContato';

export const revalidate = 60; // ISR: ficha revalida a cada minuto (RF-SITE-01)

type Props = { params: Promise<{ id: string }> };

const MAX_ID = 2_147_483_647;

function parseId(valor: string): number | null {
  if (!/^[1-9]\d*$/.test(valor)) return null;
  const id = Number(valor);
  return Number.isSafeInteger(id) && id <= MAX_ID ? id : null;
}

function carregarImovel(idBruto: string) {
  const id = parseId(idBruto);
  return id === null ? null : obterImovel(id);
}

function precoVenda(imovel: { valorVenda: number | null }): string {
  return imovel.valorVenda != null && imovel.valorVenda > 0 ? brl(imovel.valorVenda) : 'Consulte';
}

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id: idBruto } = await params;
  const id = parseId(idBruto);
  if (id === null) return { title: 'Imóvel não encontrado' };
  const imovel = await obterImovel(id);
  if (!imovel) return { title: 'Imóvel não encontrado' };
  const venda = imovel.valorVenda != null && imovel.valorVenda > 0 ? imovel.valorVenda : null;
  const aluguel = imovel.valorAluguel != null && imovel.valorAluguel > 0 ? imovel.valorAluguel : null;
  let preco = 'com valores sob consulta';
  if (venda !== null && aluguel !== null) preco = `para comprar por ${brl(venda)} ou alugar por ${brl(aluguel)}/mês`;
  else if (venda !== null) preco = `para comprar por ${brl(venda)}`;
  else if (aluguel !== null) preco = `para alugar por ${brl(aluguel)}/mês`;
  const descricao = `${TIPO_LABEL[imovel.tipo] ?? imovel.tipo} ${preco} em ${imovel.bairro}, ${imovel.cidade}/${imovel.uf}. ${imovel.descricao}`.slice(0, 160);
  const url = `/imoveis/${imovel.id}`;
  return {
    title: imovel.titulo,
    description: descricao,
    alternates: { canonical: url },
    openGraph: {
      type: 'website',
      locale: 'pt_BR',
      url,
      siteName: getSiteConfig().empresa,
      title: imovel.titulo,
      description: descricao,
      images: imovel.fotoIds[0] ? [{ url: fotoUrl(imovel.fotoIds[0]), alt: imovel.titulo }] : undefined,
    },
  };
}

export default async function FichaImovel({ params }: Props) {
  const { id: idBruto } = await params;
  const imovel = await carregarImovel(idBruto);
  if (!imovel) notFound();

  const { telefone } = getSiteConfig();
  const telefoneDigitos = telefone.replace(/\D/g, '');
  const telefoneE164 = telefoneDigitos.length >= 12 ? `+${telefoneDigitos}` : `+55${telefoneDigitos}`;
  const whatsapp = `https://wa.me/${telefoneE164.replace(/\D/g, '')}`;

  const total = (imovel.valorAluguel ?? 0) + imovel.valorCondominio + imovel.valorIptu;
  const [principal, ...restantes] = imovel.fotoIds;
  const mensagemWhatsApp = encodeURIComponent(`Olá! Tenho interesse no imóvel ${imovel.codigo} — ${imovel.titulo}.`);

  return (
    <main className="container ficha">
      <div className="ficha-conteudo">
        {/* Dados críticos primeiro: no celular aparecem acima da dobra (RF-MOB-SITE-04). */}
        <header className="ficha-topo">
          <p className="local">
            <span className={`badge ${imovel.finalidade}`}>{FINALIDADE_LABEL[imovel.finalidade] ?? imovel.finalidade}</span>
            {' '}{TIPO_LABEL[imovel.tipo] ?? imovel.tipo}
            {imovel.condominioNome ? ` — ${imovel.condominioNome}` : ''} · {imovel.bairro}, {imovel.cidade}/{imovel.uf}
          </p>
          <h1>{imovel.titulo}</h1>

          {imovel.valorVenda != null && imovel.valorVenda > 0 && (
            <p className="preco">
              {brl(imovel.valorVenda)} <span className="preco-nota">venda</span>
            </p>
          )}
          {imovel.valorAluguel != null && imovel.valorAluguel > 0 && (
            <p className={imovel.valorVenda != null && imovel.valorVenda > 0 ? 'preco secundario' : 'preco'}>
              {brl(imovel.valorAluguel)}<span style={{ fontSize: 13, color: 'var(--texto-suave)', fontWeight: 500 }}>/mês</span>
              {imovel.valorVenda != null && imovel.valorVenda > 0 && <span className="preco-nota"> · também para alugar</span>}
            </p>
          )}

          <p className="encargos">
            {imovel.valorAluguel != null && imovel.valorAluguel > 0
              ? <>+ condomínio {brl(imovel.valorCondominio)} · IPTU {brl(imovel.valorIptu)}</>
              : <>Condomínio mensal {brl(imovel.valorCondominio)} · IPTU {brl(imovel.valorIptu)}</>}
            {imovel.areaTotal != null && imovel.areaTotal > 0 ? ` · ${imovel.areaTotal} m² totais` : ''}
          </p>

          <div className="ficha-acoes">
            <a className="btn" href={`tel:${telefoneE164}`} aria-label={`Ligar para ${telefone}`}>
              Ligar agora
            </a>
            <a
              className="btn btn-secundario"
              href={`${whatsapp}?text=${mensagemWhatsApp}`}
              target="_blank"
              rel="noopener noreferrer"
            >
              WhatsApp
            </a>
          </div>
        </header>

        {imovel.fotoIds.length > 0 ? (
          <div className="galeria">
            <div className="principal">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img
                src={fotoUrl(principal)}
                alt={imovel.titulo}
                width={1120}
                height={630}
                loading="eager"
                decoding="async"
                fetchPriority="high"
              />
            </div>
            {restantes.map((fotoId) => (
              <div key={fotoId} className="secundaria">
                {/* eslint-disable-next-line @next/next/no-img-element */}
                <img
                  src={fotoUrl(fotoId)}
                  alt={`${imovel.titulo} — foto`}
                  width={560}
                  height={330}
                  loading="lazy"
                  decoding="async"
                />
              </div>
            ))}
          </div>
        ) : (
          <div className="sem-fotos">Sem fotos publicadas</div>
        )}

        <div className="caracteristicas">
          <span><strong>{imovel.quartos}</strong> quartos</span>
          <span><strong>{imovel.banheiros}</strong> banheiros</span>
          <span><strong>{imovel.vagas}</strong> vagas</span>
          {imovel.areaUtil != null && imovel.areaUtil > 0 && <span><strong>{imovel.areaUtil}</strong> m² úteis</span>}
        </div>

        <div className="descricao">
          {imovel.descricao || 'Descrição em atualização.'}
        </div>
      </div>

      <aside className="lateral" id="interesse">
        {imovel.valorAluguel != null && imovel.valorAluguel > 0 ? (
          <>
            <h3>Resumo mensal</h3>
            <div className="resumo"><span>Aluguel</span><span>{brl(imovel.valorAluguel)}</span></div>
            <div className="resumo"><span>Condomínio</span><span>{brl(imovel.valorCondominio)}</span></div>
            <div className="resumo"><span>IPTU</span><span>{brl(imovel.valorIptu)}</span></div>
            <div className="resumo total"><span>Total mensal</span><span>{brl(total)}</span></div>
            {imovel.valorVenda != null && imovel.valorVenda > 0 && (
              <div className="resumo" style={{ marginTop: 8 }}>
                <span>Preço de venda</span><span><strong>{brl(imovel.valorVenda)}</strong></span>
              </div>
            )}
          </>
        ) : (
          <>
            <h3>Resumo da venda</h3>
            <div className="resumo"><span>Preço de venda</span><span><strong>{precoVenda(imovel)}</strong></span></div>
            <div className="resumo"><span>Condomínio (mensal)</span><span>{brl(imovel.valorCondominio)}</span></div>
            <div className="resumo"><span>IPTU (mensal)</span><span>{brl(imovel.valorIptu)}</span></div>
            <div className="resumo total"><span>Custos mensais aproximados</span><span>{brl(imovel.valorCondominio + imovel.valorIptu)}</span></div>
          </>
        )}

        <h3 style={{ marginTop: 24 }}>
          {imovel.valorVenda != null && imovel.valorVenda > 0 && (imovel.valorAluguel == null || imovel.valorAluguel <= 0)
            ? 'Tenho interesse em comprar'
            : 'Tenho interesse'}
        </h3>
        <FormContato imovelId={imovel.id} />
      </aside>
    </main>
  );
}
