import Link from 'next/link';

export default function NaoEncontrado() {
  return (
    <main>
      <section className="secao">
        <div className="container">
          <div className="vazio">
            <h1>Página não encontrada</h1>
            <p>O imóvel ou página que você procura não existe ou não está mais disponível.</p>
            <Link className="btn btn-secundario" style={{ display: 'inline-block' }} href="/imoveis">
              Ver imóveis disponíveis
            </Link>
          </div>
        </div>
      </section>
    </main>
  );
}
