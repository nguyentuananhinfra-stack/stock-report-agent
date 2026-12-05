import { DOWNLOAD_URLS, RELEASES_URL, REPO_URL } from "./site";

export type PlatformAction = { label: string; href: string; icon: string; primary?: boolean };

export type Platform = {
  id: string;
  icon: string;
  name: string;
  tagline: string;
  specs: string[];
  actions: PlatformAction[];
  note?: string;
  steps: { title: string; text: string }[];
};

export const PLATFORMS: Platform[] = [
  {
    id: "macos",
    icon: "laptop_mac",
    name: "macOS",
    tagline: "Apple Silicon và Intel",
    specs: ["macOS 15 trở lên", "Apple Silicon & Intel", "Bản Mac Catalyst"],
    actions: [
      { label: "Tải cho macOS", href: DOWNLOAD_URLS.macos, icon: "download", primary: true },
    ],
    note: "File StockReportAgent-macOS.zip",
    steps: [
      { title: "Giải nén", text: "Mở file StockReportAgent-macOS.zip vừa tải để giải nén." },
      { title: "Chép vào Applications", text: "Kéo ứng dụng Stock Report Agent vào thư mục Applications." },
      {
        title: "Mở lần đầu",
        text: "Ứng dụng chưa được Apple notarize, nên lần đầu hãy bấm chuột phải (hoặc Control + bấm) vào ứng dụng, chọn Open rồi xác nhận Open.",
      },
      {
        title: "Nếu macOS vẫn chặn",
        text: "Vào Cài đặt hệ thống → Quyền riêng tư & Bảo mật, kéo xuống và bấm “Vẫn mở” (Open Anyway) cho Stock Report Agent.",
      },
    ],
  },
  {
    id: "windows",
    icon: "desktop_windows",
    name: "Windows",
    tagline: "Windows 10 và 11, 64-bit",
    specs: ["Windows 10 / 11", "x64 (64-bit)"],
    actions: [
      { label: "Tải cho Windows", href: DOWNLOAD_URLS.windows, icon: "download", primary: true },
    ],
    note: "File StockReportAgent-Windows-x64.zip",
    steps: [
      {
        title: "Giải nén",
        text: "Bấm chuột phải vào StockReportAgent-Windows-x64.zip → Extract All (Giải nén tất cả).",
      },
      { title: "Chạy ứng dụng", text: "Mở thư mục StockReportAgent vừa giải nén và chạy file StockReportAgent.exe. Không cần cài đặt thêm .NET hay Windows App SDK." },
      {
        title: "Nếu SmartScreen cảnh báo",
        text: "Bấm More info (Thông tin thêm) → Run anyway (Vẫn chạy). Cảnh báo này xuất hiện vì ứng dụng chưa được ký số.",
      },
    ],
  },
  {
    id: "ios",
    icon: "phone_iphone",
    name: "iOS",
    tagline: "iPhone và iPad",
    specs: ["iOS 18 trở lên", "Chưa có trên App Store"],
    actions: [
      { label: "Theo dõi bản phát hành", href: RELEASES_URL, icon: "new_releases", primary: true },
      { label: "Build bằng Xcode", href: REPO_URL, icon: "code" },
    ],
    note: "Cài qua TestFlight khi có, hoặc tự build bằng .NET MAUI trên máy Mac.",
    steps: [
      { title: "TestFlight", text: "Khi có bản TestFlight, đường dẫn cài đặt sẽ được đăng ở trang phát hành trên GitHub." },
      {
        title: "Hoặc tự build",
        text: "Tải mã nguồn, mở bằng Xcode trên máy Mac và cài lên thiết bị của bạn (xem phần Build từ mã nguồn bên dưới).",
      },
    ],
  },
];

export const REQUIREMENTS = [
  { platform: "macOS", value: "macOS 15 trở lên · Apple Silicon hoặc Intel" },
  { platform: "Windows", value: "Windows 10 hoặc 11 · 64-bit (x64)" },
  { platform: "iOS", value: "iOS 18 trở lên" },
  { platform: "Kết nối", value: "Cần Internet để lấy dữ liệu thị trường và gọi mô hình AI" },
];
