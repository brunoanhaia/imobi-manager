/** @type {import('next').NextConfig} */
const nextConfig = {
  // Fotos vêm da API pública com token na query — sem otimização remota.
  images: { unoptimized: true },
};

export default nextConfig;
