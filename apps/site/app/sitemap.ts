import type { MetadataRoute } from 'next';
import { listarImoveis } from '@/lib/api';
import { getSiteConfig } from '@/lib/site';

export const dynamic = 'force-dynamic';

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const { siteUrl } = getSiteConfig();
  const entries: MetadataRoute.Sitemap = [
    { url: `${siteUrl}/`, changeFrequency: 'daily', priority: 1 },
    { url: `${siteUrl}/imoveis`, changeFrequency: 'daily', priority: 0.8 },
  ];
  try {
    for (let pagina = 1; pagina <= 1000; pagina++) {
      const resultado = await listarImoveis({ pagina, tamanho: 100 }, 3600);
      for (const imovel of resultado.items) {
        entries.push({
          url: `${siteUrl}/imoveis/${imovel.id}`,
          changeFrequency: 'daily',
          priority: 0.7,
        });
      }
      if (pagina * (resultado.tamanhoPagina || 100) >= resultado.total) break;
    }
  } catch (error_) {
    // An API error must not break the build or the sitemap of static pages.
    console.error('[site] sitemap: could not list properties', error_);
  }
  return entries;
}
