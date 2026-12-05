export type Feature = { icon: string; title: string; description: string };

export const FEATURES: Feature[] = [
  {
    icon: "summarize",
    title: "Báo cáo hằng ngày bằng AI",
    description:
      "Tổng hợp thị trường, danh mục, tin tức và sự kiện thành một báo cáo gọn, chia mục rõ ràng, đọc trong vài phút.",
  },
  {
    icon: "public",
    title: "Cổ phiếu Việt Nam và Mỹ",
    description: "Theo dõi mã trên HOSE, HNX, UPCoM cùng Nasdaq, NYSE trong cùng một danh mục.",
  },
  {
    icon: "devices",
    title: "Chạy trên thiết bị của bạn",
    description:
      "Mỗi thiết bị tự lấy dữ liệu và tự gọi mô hình AI. Không có máy chủ trung tâm gom dữ liệu của mọi người.",
  },
  {
    icon: "key_off",
    title: "Không cần API key",
    description:
      "Dùng các API mô hình AI miễn phí không yêu cầu key. Bạn không phải đăng ký hay nhập khóa nào.",
  },
  {
    icon: "alt_route",
    title: "Tự chọn và đổi mô hình",
    description:
      "Mỗi tác vụ (nghiên cứu, tin tức, phân tích) dùng mô hình phù hợp; tự chuyển sang mô hình khác khi lỗi hoặc bị giới hạn.",
  },
  {
    icon: "folder_special",
    title: "Danh mục theo nhóm",
    description: "Sắp xếp mã theo nhóm, thêm ghi chú riêng cho từng cổ phiếu, kèm logo thật của công ty.",
  },
  {
    icon: "notifications_active",
    title: "Cảnh báo giá",
    description: "Đặt ngưỡng giá cho từng mã để không bỏ lỡ biến động bạn quan tâm.",
  },
  {
    icon: "history",
    title: "Lịch sử báo cáo",
    description: "Xem lại các báo cáo trước để so sánh diễn biến qua từng ngày.",
  },
  {
    icon: "contrast",
    title: "Giao diện sáng / tối",
    description: "Thiết kế theo Material với icon của Google, chuyển giữa chế độ sáng và tối.",
  },
];
