import type { Metadata, Viewport } from 'next';
import Link from 'next/link';
import './globals.css';

const EMPRESA = process.env.NEXT_PUBLIC_EMPRESA_NOME ?? 'Imobiliária Horizonte';
const TELEFONE = process.env.NEXT_PUBLIC_EMPRESA_TELEFONE ?? '(11) 3333-0000';
const EMAIL = process.env.NEXT_PUBLIC_EMPRESA_EMAIL ?? 'contato@horizonteimoveis.com.br';

export const metadata: Metadata = {
  title: {
    default: `${EMPRESA} — Imóveis para alugar e comprar`,
    template: `%s | ${EMPRESA}`,
  },
  description: `Imóveis para locação e venda em ${EMPRESA}: casas, apartamentos e comerciais. Fale com nossos corretores.`,
};

export const viewport: Viewport = {
  width: 'device-width',
  initialScale: 1,
  themeColor: '#0f172a',
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="pt-BR">
      <body>
        <header className="site-header">
          <div className="container">
            <Link href="/" className="brand">
              {EMPRESA.split(' ')[0].toUpperCase()}
              <span>.</span>
            </Link>
            <nav>
              <Link href="/">Início</Link>
              <Link href="/imoveis">Imóveis</Link>
              <a href={`tel:${TELEFONE.replace(/\D/g, '')}`} aria-label={`Ligar para ${TELEFONE}`}>
                <span className="telefone-curto">Ligar</span>
                <span className="telefone-completo">{TELEFONE}</span>
              </a>
            </nav>
          </div>
        </header>

        {children}

        <footer className="site-footer">
          <div className="container">
            <div>
              <div className="brand" style={{ marginBottom: 6 }}>{EMPRESA}</div>
              <div>CRECI 12345-J · CNPJ 12.345.678/0001-90</div>
            </div>
            <div>
              <div>{TELEFONE}</div>
              <div>{EMAIL}</div>
            </div>
            <div>
              <div>© {new Date().getFullYear()} {EMPRESA}</div>
              <div style={{ opacity: 0.6 }}>Sistema: Imobi Manager</div>
            </div>
          </div>
        </footer>
      </body>
    </html>
  );
}
