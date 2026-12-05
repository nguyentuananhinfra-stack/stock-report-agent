export type ReportSection = { letter: string; icon: string; title: string; items: string[] };

export const REPORT_SECTIONS: ReportSection[] = [
  {
    letter: "A",
    icon: "monitoring",
    title: "Tổng quan thị trường",
    items: ["VN-Index, VN30, HNX, UPCoM", "S&P 500, Nasdaq, Dow Jones", "Vàng, dầu và các chỉ báo khác"],
  },
  {
    letter: "B",
    icon: "list_alt",
    title: "Danh mục theo dõi",
    items: ["Giá, % thay đổi, khối lượng", "Tin mới nhất của từng mã", "Đánh giá mức tác động của tin"],
  },
  {
    letter: "C",
    icon: "psychology",
    title: "Phân tích AI",
    items: [
      "Tin tích cực và tiêu cực",
      "Biến động bất thường",
      "Cơ hội và rủi ro",
      "Triển vọng ngắn hạn",
    ],
  },
  {
    letter: "D",
    icon: "event_upcoming",
    title: "Sự kiện sắp tới",
    items: ["Sự kiện doanh nghiệp liên quan đến danh mục", "Các mốc cần chú ý trong những ngày tới"],
  },
  {
    letter: "E",
    icon: "task_alt",
    title: "Tóm tắt",
    items: ["Những điểm chính trong ngày", "Gói gọn trong vài dòng để đọc nhanh"],
  },
];
