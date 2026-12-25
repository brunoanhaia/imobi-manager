import type { Metadata } from 'next';
import Link from 'next/link';
import { FINALIDADE_LABEL, fotoUrl, listarImoveis, precoPrincipal, TIPO_LABEL } from '@/lib/api';
import { getSiteConfig } from '@/lib/site';

export const revalidate = 60;

export async function generateMetadata(): Promise<Metadata> {
  const { empresa, tituloPadrao, descricaoPadrao } = getSiteConfig();
  return {
    alternates: { canonical: '/' },
    openGraph: {
      type: 'website',
      locale: 'pt_BR',
      url: '/',
      siteName: empresa,
      title: tituloPadrao,
      description: descricaoPadrao,
    },
  };
}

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
              {destaques.items.map((imovel, indice) => {
                const preco = precoPrincipal(imovel);
                const capa = imovel.fotoCapaId;
                return (
                  <Link key={imovel.id} href={`/imoveis/${imovel.id}`} className="card">
                    {capa ? (
                      <div className="foto">
                        {/* eslint-disable-next-line @next/next/no-img-element */}
                        <img
                          src={fotoUrl(capa)}
                          alt={imovel.titulo}
                          width={640}
                          height={400}
                          loading={indice === 0 ? 'eager' : 'lazy'}
                          decoding="async"
                          fetchPriority={indice === 0 ? 'high' : undefined}
                          sizes="(max-width: 560px) 100vw, (max-width: 1120px) 33vw, 360px"
                        />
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
                        {imovel.areaUtil != null && imovel.areaUtil > 0 && <span>{imovel.areaUtil} m²</span>}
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
