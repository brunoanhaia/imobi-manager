import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { brl, FINALIDADE_LABEL, fotoUrl, obterImovel, TIPO_LABEL } from '@/lib/api';
import FormContato from './FormContato';

export const revalidate = 60; // ISR: ficha revalida a cada minuto (RF-SITE-01)

type Props = { params: Promise<{ id: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id } = await params;
  const imovel = await obterImovel(Number(id));
  if (!imovel) return { title: 'Imóvel não encontrado' };
  const finalidade = imovel.valorVenda
    ? `para vender — ${brl(imovel.valorVenda)}`
    : `para alugar — ${brl(imovel.valorAluguel ?? 0)}/mês`;
  return {
    title: imovel.titulo,
    description: `${TIPO_LABEL[imovel.tipo] ?? imovel.tipo} ${finalidade} em ${imovel.bairro}, ${imovel.cidade}/${imovel.uf}. ${imovel.descricao.slice(0, 120)}`,
  };
}

export default async function FichaImovel({ params }: Props) {
  const { id } = await params;
  const imovel = await obterImovel(Number(id));
  if (!imovel) notFound();

  const total = (imovel.valorAluguel ?? 0) + imovel.valorCondominio + imovel.valorIptu;
  const [principal, ...restantes] = imovel.fotoIds;

  return (
    <main className="container ficha">
      <div>
        {imovel.fotoIds.length > 0 ? (
          <div className="galeria">
            <div className="principal">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img src={fotoUrl(principal)} alt={imovel.titulo} />
            </div>
            {restantes.map((fotoId) => (
              <div key={fotoId} className="secundaria">
                {/* eslint-disable-next-line @next/next/no-img-element */}
                <img src={fotoUrl(fotoId)} alt={`${imovel.titulo} — foto`} />
              </div>
            ))}
          </div>
        ) : (
          <div className="sem-fotos">Sem fotos publicadas</div>
        )}

        <h1>{imovel.titulo}</h1>
        <p className="local">
          <span className={`badge ${imovel.finalidade}`}>{FINALIDADE_LABEL[imovel.finalidade] ?? imovel.finalidade}</span>
          {' '}{TIPO_LABEL[imovel.tipo] ?? imovel.tipo}
          {imovel.condominioNome ? ` — ${imovel.condominioNome}` : ''} · {imovel.bairro}, {imovel.cidade}/{imovel.uf}
        </p>
        {imovel.valorVenda && (
          <p className="preco">
            {brl(imovel.valorVenda)}
            <span style={{ fontSize: 13, color: 'var(--texto-suave)', fontWeight: 500 }}>{imovel.valorAluguel ? ' (venda) · também para alugar: ' : ' (venda)'}</span>
            {imovel.valorAluguel && <span style={{ fontSize: 18 }}>{brl(imovel.valorAluguel)}<span style={{ fontSize: 13, color: 'var(--texto-suave)', fontWeight: 500 }}>/mês</span></span>}
          </p>
        )}
        {!imovel.valorVenda && imovel.valorAluguel && (
          <p className="preco">
            {brl(imovel.valorAluguel)}
            <span style={{ fontSize: 13, color: 'var(--texto-suave)', fontWeight: 500 }}>/mês</span>
          </p>
        )}
        <p className="encargos">
          {imovel.valorAluguel ? <>+ condomínio {brl(imovel.valorCondominio)} · IPTU {brl(imovel.valorIptu)}</> : <>condomínio {brl(imovel.valorCondominio)} · IPTU {brl(imovel.valorIptu)}</>}
          {imovel.areaTotal ? ` · ${imovel.areaTotal} m² totais` : ''}
        </p>

        <div className="caracteristicas">
          <span><strong>{imovel.quartos}</strong> quartos</span>
          <span><strong>{imovel.banheiros}</strong> banheiros</span>
          <span><strong>{imovel.vagas}</strong> vagas</span>
          {imovel.areaUtil && <span><strong>{imovel.areaUtil}</strong> m² úteis</span>}
        </div>

        <div className="descricao" style={{ marginTop: 20 }}>
          {imovel.descricao || 'Descrição em atualização.'}
        </div>
      </div>

      <aside className="lateral">
        {imovel.valorAluguel ? (
          <>
            <h3>Resumo mensal</h3>
            <div className="resumo"><span>Aluguel</span><span>{brl(imovel.valorAluguel)}</span></div>
            <div className="resumo"><span>Condomínio</span><span>{brl(imovel.valorCondominio)}</span></div>
            <div className="resumo"><span>IPTU</span><span>{brl(imovel.valorIptu)}</span></div>
            <div className="resumo total"><span>Total mensal</span><span>{brl(total)}</span></div>
            {imovel.valorVenda && (
              <div className="resumo" style={{ marginTop: 8 }}>
                <span>Preço de venda</span><span><strong>{brl(imovel.valorVenda)}</strong></span>
              </div>
            )}
          </>
        ) : (
          <>
            <h3>Resumo da venda</h3>
            <div className="resumo"><span>Preço de venda</span><span><strong>{brl(imovel.valorVenda ?? 0)}</strong></span></div>
            <div className="resumo"><span>Condomínio (mensal)</span><span>{brl(imovel.valorCondominio)}</span></div>
            <div className="resumo"><span>IPTU (mensal)</span><span>{brl(imovel.valorIptu)}</span></div>
            <div className="resumo total"><span>Custos mensais aproximados</span><span>{brl(imovel.valorCondominio + imovel.valorIptu)}</span></div>
          </>
        )}

        <h3 style={{ marginTop: 24 }}>
          {imovel.valorVenda && !imovel.valorAluguel ? 'Tenho interesse em comprar' : 'Tenho interesse'}
        </h3>
        <FormContato imovelId={imovel.id} />
      </aside>
    </main>
  );
}
