import type { MetadataRoute } from 'next';
import { listarImoveis } from '@/lib/api';
import { SITE_URL } from '@/lib/site';

export const revalidate = 3600;

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const entries: MetadataRoute.Sitemap = [
    { url: `${SITE_URL}/`, changeFrequency: 'daily', priority: 1 },
    { url: `${SITE_URL}/imoveis`, changeFrequency: 'daily', priority: 0.8 },
  ];
  try {
    for (let pagina = 1; pagina <= 1000; pagina++) {
      const resultado = await listarImoveis({ pagina, tamanho: 100 });
      for (const imovel of resultado.items) {
        entries.push({
          url: `${SITE_URL}/imoveis/${imovel.id}`,
          changeFrequency: 'daily',
          priority: 0.7,
        });
      }
      if (pagina * (resultado.tamanhoPagina || 100) >= resultado.total) break;
    }
  } catch (erro) {
    // Um erro da API não derruba o build nem o sitemap das páginas fixas.
    console.error('[site] sitemap: não foi possível listar imóveis', erro);
  }
  return entries;
}
