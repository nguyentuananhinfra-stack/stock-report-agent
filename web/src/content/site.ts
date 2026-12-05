export const SITE = {
  name: "Stock Report Agent",
  title: "Stock Report Agent — Báo cáo cổ phiếu hằng ngày bằng AI",
  description:
    "Ứng dụng nghiên cứu cổ phiếu Việt Nam và Mỹ, tự viết báo cáo hằng ngày bằng AI ngay trên thiết bị của bạn. Không cần API key, có dẫn nguồn cho từng tin. Có bản cho macOS, Windows và iOS.",
  shortDescription: "Báo cáo cổ phiếu Việt Nam và Mỹ mỗi ngày, do AI soạn ngay trên thiết bị của bạn.",
} as const;

export const REPO_URL = "https://github.com/nguyentuananhinfra-stack/stock-report-agent";
export const RELEASES_URL = `${REPO_URL}/releases/latest`;
export const ISSUES_URL = `${REPO_URL}/issues`;

export const DOWNLOAD_URLS = {
  macos: `${RELEASES_URL}/download/StockReportAgent-macOS.zip`,
  windows: `${RELEASES_URL}/download/StockReportAgent-Windows-x64.zip`,
} as const;

export const DISCLAIMER =
  "Phân tích của AI chỉ mang tính tham khảo, không đảm bảo lợi nhuận và không thay thế quyết định đầu tư của bạn.";

export const NAV_LINKS = [
  { href: "/#tinh-nang", label: "Tính năng" },
  { href: "/#kien-truc", label: "Cách hoạt động" },
  { href: "/#bao-cao", label: "Báo cáo" },
  { href: "/#faq", label: "Hỏi đáp" },
] as const;
