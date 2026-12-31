import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  /* Tối ưu hiệu năng nén HTTP & tree-shaking cho thư viện icon/biểu đồ (NFR-01, NFR-08) */
  compress: true,
  poweredByHeader: false,
  cacheComponents: true,
  partialPrefetching: true,
  experimental: {
    optimizePackageImports: ["lucide-react", "recharts"],
  },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
