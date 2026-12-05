import type { NextConfig } from "next";

// Khi deploy lên GitHub Pages dạng project page (vd: https://<user>.github.io/<repo>),
// đặt biến môi trường NEXT_PUBLIC_BASE_PATH="/<repo>" lúc build.
const basePath = process.env.NEXT_PUBLIC_BASE_PATH || undefined;

const nextConfig: NextConfig = {
  // Xuất ra site tĩnh trong thư mục `out/` để host miễn phí (GitHub Pages, Vercel...).
  // Lưu ý: cacheComponents và partialPrefetching chưa hỗ trợ static export nên không bật.
  output: "export",
  trailingSlash: true,
  basePath,
  images: { unoptimized: true },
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
