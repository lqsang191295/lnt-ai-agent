import type { NextConfig } from "next";

const config: NextConfig = {
  poweredByHeader: false,
  experimental: { proxyTimeout: 180_000 },
  async rewrites() {
    return [
      {
        source: "/api/setup",
        destination: "http://127.0.0.1:5080/api/setup",
      },
      { source: "/api/:path*", destination: "http://127.0.0.1:5083/api/:path*" },
    ];
  },
};

export default config;
