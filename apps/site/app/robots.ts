import type { MetadataRoute } from 'next';
import { getSiteConfig } from '@/lib/site';

export const dynamic = 'force-dynamic';

export default function robots(): MetadataRoute.Robots {
  const { siteUrl } = getSiteConfig();
  return {
    rules: { userAgent: '*', allow: ['/', '/api/fotos/'], disallow: '/api/' },
    sitemap: `${siteUrl}/sitemap.xml`,
  };
}
