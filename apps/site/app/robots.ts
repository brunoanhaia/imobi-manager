import type { MetadataRoute } from 'next';
import { getSiteConfig } from '@/lib/site';

export const revalidate = 3600;

export default function robots(): MetadataRoute.Robots {
  const { siteUrl } = getSiteConfig();
  return {
    rules: { userAgent: '*', allow: ['/', '/api/fotos/'], disallow: '/api/' },
    sitemap: `${siteUrl}/sitemap.xml`,
  };
}
