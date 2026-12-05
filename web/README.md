# Stock Report Agent – Website

Trang giới thiệu và tải ứng dụng **Stock Report Agent**, viết bằng Next.js (App Router) + TypeScript + Tailwind CSS. Site được xuất ra HTML tĩnh (`output: "export"`) nên có thể host miễn phí trên GitHub Pages hoặc Vercel.

## Cấu trúc

```
src/
  app/          # Các trang: / (trang chủ), /download, 404, layout, favicon (icon.svg)
  components/   # Thành phần giao diện (Header, Footer, AppPreview, Faq...)
  content/      # Nội dung chữ và hằng số (link tải, FAQ, tính năng...)
public/         # File tĩnh (.nojekyll cho GitHub Pages)
```

Muốn sửa nội dung (câu chữ, link tải, câu hỏi thường gặp), chỉ cần sửa các file trong `src/content/`.

Icon dùng **Google Material Symbols (Rounded)**, nạp qua Google Fonts trong `src/app/layout.tsx`. Dùng component `<Icon name="..." />` (`src/components/Icon.tsx`); tên icon tra tại https://fonts.google.com/icons.

## Chạy khi phát triển

Yêu cầu Node.js 20.9 trở lên.

```bash
npm install
npm run dev
```

Mở http://localhost:3000.

## Build

```bash
npm run lint
npm run build
```

Kết quả nằm trong thư mục `out/` (gồm `index.html`, `download/index.html`, `404.html`...). Có thể xem thử bằng một static server bất kỳ, ví dụ:

```bash
npx serve out
```

## Deploy miễn phí

### Cách 1: Vercel

1. Đẩy code lên GitHub.
2. Vào https://vercel.com → **Add New… → Project** → chọn repo.
3. Ở **Root Directory**, chọn thư mục `web`. Framework Preset để **Next.js**, giữ nguyên lệnh build mặc định.
4. Bấm **Deploy**. Vercel tự build lại mỗi khi có commit mới.

Không cần đặt `NEXT_PUBLIC_BASE_PATH` khi dùng Vercel.

### Cách 2: GitHub Pages

GitHub Pages dạng project page phục vụ site tại `https://<user>.github.io/<repo>/`, nên cần build với `NEXT_PUBLIC_BASE_PATH="/<repo>"`. (Nếu dùng tên miền riêng hoặc repo `<user>.github.io` thì bỏ biến này.)

1. Trong repo trên GitHub: **Settings → Pages → Build and deployment → Source: GitHub Actions**.
2. Tạo file `.github/workflows/deploy-web.yml` ở **gốc repo** với nội dung:

```yaml
name: Deploy website

on:
  push:
    branches: [main]
    paths: ["web/**"]
  workflow_dispatch:

permissions:
  contents: read
  pages: write
  id-token: write

concurrency:
  group: pages
  cancel-in-progress: true

jobs:
  build:
    runs-on: ubuntu-latest
    defaults:
      run:
        working-directory: web
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-node@v4
        with:
          node-version: 22
          cache: npm
          cache-dependency-path: web/package-lock.json
      - run: npm ci
      - run: npm run build
        env:
          # Đổi thành tên repo của bạn
          NEXT_PUBLIC_BASE_PATH: /stock-report-agent
      - uses: actions/upload-pages-artifact@v3
        with:
          path: web/out

  deploy:
    needs: build
    runs-on: ubuntu-latest
    environment:
      name: github-pages
      url: ${{ steps.deployment.outputs.page_url }}
    steps:
      - id: deployment
        uses: actions/deploy-pages@v4
```

3. Commit và push. Sau khi workflow chạy xong, site có tại `https://<user>.github.io/<repo>/`.

File `public/.nojekyll` đã có sẵn để GitHub Pages không bỏ qua thư mục `_next/`.

### Biến môi trường (tùy chọn)

| Biến | Ý nghĩa |
| --- | --- |
| `NEXT_PUBLIC_BASE_PATH` | Đường dẫn gốc khi host trong thư mục con, vd `/stock-report-agent` (GitHub Pages). |
| `NEXT_PUBLIC_SITE_URL` | URL đầy đủ của site, vd `https://example.com`, dùng làm `metadataBase` cho thẻ Open Graph. |

## Link tải

Các nút tải trỏ tới GitHub Releases của repo `nguyentuananhinfra-stack/stock-report-agent`:

- macOS: `releases/latest/download/StockReportAgent-macOS.zip`
- Windows: `releases/latest/download/StockReportAgent-Windows-x64.zip`

Khi phát hành bản mới, chỉ cần đính kèm file đúng tên như trên vào release; link trên site tự trỏ tới bản mới nhất. Sửa link trong `src/content/site.ts`.
