import Link from 'next/link';
import { brl, FINALIDADE_LABEL, fotoUrl, listarImoveis, precoPrincipal, TIPO_LABEL } from '@/lib/api';

export const revalidate = 60;

export default async function Home() {
  const destaques = await listarImoveis();

  return (
    <main>
      <section className="hero">
        <div className="container">
          <h1>Imóveis para alugar e comprar</h1>
          <p>Casas, apartamentos e imóveis comerciais selecionados pela nossa equipe de corretores.</p>
        </div>
      </section>

      <section className="secao">
        <div className="container">
          <h2>Imóveis disponíveis</h2>
          {destaques.items.length === 0 ? (
            <div className="vazio">
              Nenhum imóvel publicado no momento — volte em breve.
            </div>
          ) : (
            <div className="grade">
              {destaques.items.map((imovel) => {
                const preco = precoPrincipal(imovel);
                return (
                  <Link key={imovel.id} href={`/imoveis/${imovel.id}`} className="card">
                    {imovel.fotoCapaId ? (
                      <div className="foto">
                        {/* eslint-disable-next-line @next/next/no-img-element */}
                        <img src={fotoUrl(imovel.fotoCapaId)} alt={imovel.titulo} />
                      </div>
                    ) : (
                      <div className="sem-foto">{TIPO_LABEL[imovel.tipo] ?? imovel.tipo}</div>
                    )}
                    <div className="corpo">
                      <p className="titulo">{imovel.titulo}</p>
                      <p className="local">
                        <span className={`badge ${imovel.finalidade}`}>{FINALIDADE_LABEL[imovel.finalidade] ?? imovel.finalidade}</span>
                        {' '}{imovel.bairro} — {imovel.cidade}/{imovel.uf}
                      </p>
                      <p className="preco">{preco.valor}<span style={{ fontSize: 12, color: 'var(--texto-suave)', fontWeight: 500 }}>{preco.sufixo}</span></p>
                      <div className="detalhes">
                        <span>{imovel.quartos} quartos</span>
                        <span>{imovel.vagas} vagas</span>
                        {imovel.areaUtil && <span>{imovel.areaUtil} m²</span>}
                      </div>
                    </div>
                  </Link>
                );
              })}
            </div>
          )}
        </div>
      </section>
    </main>
  );
}
