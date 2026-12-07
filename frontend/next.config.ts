import type { NextConfig } from "next";

// O navegador chama /api no próprio frontend, que repassa ao backend (dispensa CORS).
// Os rewrites são resolvidos no build: defina BACKEND_URL antes de `npm run build`.
const nextConfig: NextConfig = {
  output: "standalone", // imagem Docker só com o necessário para executar
  async rewrites() {
    return [
      {
        source: "/api/:path*",
        destination: `${process.env.BACKEND_URL ?? "http://localhost:5080"}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
