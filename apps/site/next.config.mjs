/** @type {import('next').NextConfig} */
const nextConfig = {
  // Fotos vêm do proxy /api/fotos/[id] (Route Handler server-side) — sem otimização remota.
  images: { unoptimized: true },
};

export default nextConfig;
