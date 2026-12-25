import type { Metadata, Viewport } from 'next';
import Link from 'next/link';
import { CNPJ, CRECI, DESCRICAO_PADRAO, EMAIL, EMPRESA, SITE_URL, TELEFONE, TITULO_PADRAO } from '@/lib/site';
import './globals.css';

export const metadata: Metadata = {
  metadataBase: new URL(SITE_URL),
  title: {
    default: TITULO_PADRAO,
    template: `%s | ${EMPRESA}`,
  },
  description: DESCRICAO_PADRAO,
};

export const viewport: Viewport = {
  width: 'device-width',
  initialScale: 1,
  themeColor: '#0f172a',
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  const registro = [CRECI && `CRECI ${CRECI}`, CNPJ && `CNPJ ${CNPJ}`].filter(Boolean).join(' · ');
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
              {registro && <div>{registro}</div>}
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
