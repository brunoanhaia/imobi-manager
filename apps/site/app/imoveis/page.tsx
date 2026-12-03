import Link from 'next/link';
import { brl, FINALIDADE_LABEL, fotoUrl, listarImoveis, precoPrincipal, TIPO_LABEL } from '@/lib/api';

export const metadata = {
  title: 'Imóveis para alugar e comprar',
  description: 'Busca de imóveis para locação e venda: filtre por tipo, finalidade, faixa de preço e quartos.',
};

type Params = Promise<Record<string, string | string[] | undefined>>;

function texto(valor: string | string[] | undefined): string | undefined {
  const v = Array.isArray(valor) ? valor[0] : valor;
  return v && v.trim() ? v.trim() : undefined;
}

export default async function Imoveis({ searchParams }: { searchParams: Params }) {
  const sp = await searchParams;
  const filtros = {
    search: texto(sp.search),
    tipo: texto(sp.tipo),
    finalidade: texto(sp.finalidade),
    valorAluguelDe: texto(sp.valorAluguelDe),
    valorAluguelAte: texto(sp.valorAluguelAte),
    valorVendaDe: texto(sp.valorVendaDe),
    valorVendaAte: texto(sp.valorVendaAte),
    quartosMin: texto(sp.quartosMin),
    pagina: Number(texto(sp.pagina) ?? 1) || 1,
  };

  const resultado = await listarImoveis(filtros);
  const totalPaginas = Math.max(1, Math.ceil(resultado.total / resultado.tamanhoPagina));
  const pagina = Math.min(filtros.pagina, totalPaginas);
  const filtrosAtivos = [
    filtros.search, filtros.tipo, filtros.finalidade,
    filtros.valorAluguelDe, filtros.valorAluguelAte,
    filtros.valorVendaDe, filtros.valorVendaAte, filtros.quartosMin,
  ].filter(Boolean).length;
  const titulo = filtros.finalidade === 'venda'
    ? 'Imóveis para comprar'
    : filtros.finalidade === 'locacao'
      ? 'Imóveis para alugar'
      : 'Imóveis para alugar ou comprar';

  const queryAtual = (novaPagina: number) => {
    const query = new URLSearchParams();
    if (filtros.search) query.set('search', filtros.search);
    if (filtros.tipo) query.set('tipo', filtros.tipo);
    if (filtros.finalidade) query.set('finalidade', filtros.finalidade);
    if (filtros.valorAluguelDe) query.set('valorAluguelDe', filtros.valorAluguelDe);
    if (filtros.valorAluguelAte) query.set('valorAluguelAte', filtros.valorAluguelAte);
    if (filtros.valorVendaDe) query.set('valorVendaDe', filtros.valorVendaDe);
    if (filtros.valorVendaAte) query.set('valorVendaAte', filtros.valorVendaAte);
    if (filtros.quartosMin) query.set('quartosMin', filtros.quartosMin);
    if (novaPagina > 1) query.set('pagina', String(novaPagina));
    const qs = query.toString();
    return qs ? `/imoveis?${qs}` : '/imoveis';
  };

  return (
    <main>
      <section className="hero" style={{ padding: '32px 0' }}>
        <div className="container">
          <h1>{titulo}</h1>
          <p>{resultado.total} imóvel(is) encontrado(s) com os filtros atuais.</p>
        </div>
      </section>

      <section className="secao" style={{ paddingTop: 0 }}>
        <div className="container">
          {/* Form nativo (GET): funciona sem JS; no celular os filtros colapsam. */}
          <form className="filtros" action="/imoveis" method="get">
            <details className="filtros-details" open>
              <summary>
                Filtros
                {filtrosAtivos > 0 && <span className="filtros-contador">{filtrosAtivos}</span>}
              </summary>
              <div className="filtros-grid">
                <div>
                  <label htmlFor="finalidade">Quero</label>
                  <select id="finalidade" name="finalidade" defaultValue={filtros.finalidade ?? ''}>
                    <option value="">Alugar ou comprar</option>
                    <option value="locacao">Alugar</option>
                    <option value="venda">Comprar</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="search">Onde?</label>
                  <input id="search" name="search" type="search" enterKeyHint="search" placeholder="Bairro, cidade ou título" defaultValue={filtros.search ?? ''} />
                </div>
                <div>
                  <label htmlFor="tipo">Tipo</label>
                  <select id="tipo" name="tipo" defaultValue={filtros.tipo ?? ''}>
                    <option value="">Todos</option>
                    {Object.entries(TIPO_LABEL).map(([valor, rotulo]) => (
                      <option key={valor} value={valor}>{rotulo}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label htmlFor="valorAluguelAte">Aluguel até (R$)</label>
                  <input id="valorAluguelAte" name="valorAluguelAte" type="number" inputMode="numeric" min={0} placeholder="5.000" defaultValue={filtros.valorAluguelAte ?? ''} />
                </div>
                <div>
                  <label htmlFor="valorVendaAte">Venda até (R$)</label>
                  <input id="valorVendaAte" name="valorVendaAte" type="number" inputMode="numeric" min={0} placeholder="2.000.000" defaultValue={filtros.valorVendaAte ?? ''} />
                </div>
                <div>
                  <label htmlFor="quartosMin">Quartos (mín.)</label>
                  <select id="quartosMin" name="quartosMin" defaultValue={filtros.quartosMin ?? ''}>
                    <option value="">Qualquer</option>
                    <option value="1">1+</option>
                    <option value="2">2+</option>
                    <option value="3">3+</option>
                    <option value="4">4+</option>
                  </select>
                </div>
              </div>
            </details>
            <div className="filtros-acoes">
              <button className="btn" type="submit">Buscar imóveis</button>
            </div>
          </form>
        </div>
      </section>

      <section className="secao" style={{ paddingTop: 0 }}>
        <div className="container">
          {resultado.items.length === 0 ? (
            <div className="vazio">
              Nenhum imóvel encontrado com esses filtros.
              <div style={{ marginTop: 12 }}>
                <Link className="btn btn-secundario" style={{ display: 'inline-block' }} href="/imoveis">Limpar busca</Link>
              </div>
            </div>
          ) : (
            <div className="grade">
              {resultado.items.map((imovel, indice) => {
                const preco = precoPrincipal(imovel);
                return (
                  <Link key={imovel.id} href={`/imoveis/${imovel.id}`} className="card">
                    {imovel.fotoCapaId ? (
                      <div className="foto">
                        {/* eslint-disable-next-line @next/next/no-img-element */}
                        <img
                          src={fotoUrl(imovel.fotoCapaId)}
                          alt={imovel.titulo}
                          width={640}
                          height={400}
                          loading={indice === 0 ? 'eager' : 'lazy'}
                          decoding="async"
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
                        {imovel.areaUtil && <span>{imovel.areaUtil} m²</span>}
                      </div>
                    </div>
                  </Link>
                );
              })}
            </div>
          )}

          {totalPaginas > 1 && (
            <div className="paginacao">
              {pagina > 1 && <Link href={queryAtual(pagina - 1)}>« Anterior</Link>}
              <span className="atual">{pagina} de {totalPaginas}</span>
              {pagina < totalPaginas && <Link href={queryAtual(pagina + 1)}>Próxima »</Link>}
            </div>
          )}
        </div>
      </section>
    </main>
  );
}
