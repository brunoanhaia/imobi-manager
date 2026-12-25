import type { Metadata, Viewport } from 'next';
import Link from 'next/link';
import { getSiteConfig } from '@/lib/site';
import './globals.css';

// Runtime SITE_URL/EMPRESA_* apply on the first response (no prerender/ISR).
// Server fetches below must set next.revalidate explicitly or hit the API every request.
export const dynamic = 'force-dynamic';

export function generateMetadata(): Metadata {
  const { siteUrl, empresa, tituloPadrao, descricaoPadrao } = getSiteConfig();
  return {
    metadataBase: new URL(siteUrl),
    title: {
      default: tituloPadrao,
      template: `%s | ${empresa}`,
    },
    description: descricaoPadrao,
  };
}

export const viewport: Viewport = {
  width: 'device-width',
  initialScale: 1,
  themeColor: '#0f172a',
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  const { empresa, telefone, email, creci, cnpj } = getSiteConfig();
  const registro = [creci && `CRECI ${creci}`, cnpj && `CNPJ ${cnpj}`].filter(Boolean).join(' · ');
  return (
    <html lang="pt-BR">
      <body>
        <header className="site-header">
          <div className="container">
            <Link href="/" className="brand">
              {empresa.split(' ')[0].toUpperCase()}
              <span>.</span>
            </Link>
            <nav>
              <Link href="/">Início</Link>
              <Link href="/imoveis">Imóveis</Link>
              <a href={`tel:${telefone.replace(/\D/g, '')}`} aria-label={`Ligar para ${telefone}`}>
                <span className="telefone-curto">Ligar</span>
                <span className="telefone-completo">{telefone}</span>
              </a>
            </nav>
          </div>
        </header>

        {children}

        <footer className="site-footer">
          <div className="container">
            <div>
              <div className="brand" style={{ marginBottom: 6 }}>{empresa}</div>
              {registro && <div>{registro}</div>}
            </div>
            <div>
              <div>{telefone}</div>
              <div>{email}</div>
            </div>
            <div>
              <div>© {new Date().getFullYear()} {empresa}</div>
              <div style={{ opacity: 0.6 }}>Sistema: Imobi Manager</div>
            </div>
          </div>
        </footer>
      </body>
    </html>
  );
}
