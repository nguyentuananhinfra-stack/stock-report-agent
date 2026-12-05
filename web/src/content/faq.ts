export type FaqItem = { question: string; answer: string[] };

export const FAQ_ITEMS: FaqItem[] = [
  {
    question: "Tôi có cần API key hay tài khoản AI không?",
    answer: [
      "Không. Ứng dụng dùng các API mô hình AI miễn phí không yêu cầu key (OpenCode Zen, Kilo Code, OVHcloud AI Endpoints). Bạn không phải đăng ký hay nhập khóa nào.",
      "Ứng dụng tự chọn mô hình cho từng tác vụ và tự chuyển sang mô hình khác khi một mô hình bị lỗi hoặc bị giới hạn.",
    ],
  },
  {
    question: "Dữ liệu của tôi được lưu ở đâu?",
    answer: [
      "Danh mục theo dõi, ghi chú, cảnh báo giá và lịch sử báo cáo được lưu trên thiết bị của bạn. Dự án không có máy chủ trung tâm thu thập dữ liệu người dùng.",
      "Khi tạo báo cáo, thiết bị gọi trực tiếp đến các nguồn dữ liệu công khai và gửi nội dung cần phân tích (như mã cổ phiếu, số liệu, tin tức) đến mô hình AI.",
    ],
  },
  {
    question: "Ứng dụng hỗ trợ những thị trường nào?",
    answer: [
      "Cổ phiếu Việt Nam trên HOSE, HNX, UPCoM và cổ phiếu Mỹ trên Nasdaq, NYSE. Phần tổng quan còn có các chỉ số như VN-Index, VN30, S&P 500, Nasdaq, Dow Jones cùng giá vàng, dầu.",
    ],
  },
  {
    question: "Dữ liệu lấy từ đâu?",
    answer: [
      "Từ các nguồn công khai: VNDirect và SSI iBoard cho giá, chỉ số, báo cáo tài chính và sự kiện doanh nghiệp Việt Nam; Yahoo Finance cho cổ phiếu Mỹ; tin tức từ Google News, CafeF, VnExpress, Vietstock và Yahoo Finance.",
    ],
  },
  {
    question: "Số liệu trong báo cáo có đáng tin không?",
    answer: [
      "Các chỉ báo như MA20/MA50, RSI, khối lượng so với trung bình 20 phiên được tính bằng code. Câu nào của AI chứa con số không có trong dữ liệu gốc sẽ bị loại. Mỗi tin có link nguồn và mỗi mức giá ghi rõ là giá trong phiên, giá trễ hay giá đóng cửa.",
      "Dù vậy, dữ liệu từ nguồn công khai vẫn có thể chậm hoặc sai. Hãy đối chiếu với nguồn chính thức trước khi ra quyết định.",
    ],
  },
  {
    question: "Đây có phải lời khuyên đầu tư không?",
    answer: [
      "Không. Phân tích của AI chỉ mang tính tham khảo, không đảm bảo lợi nhuận và không thay thế quyết định đầu tư của bạn.",
    ],
  },
  {
    question: "Ứng dụng chạy trên những nền tảng nào?",
    answer: [
      "macOS 15 trở lên (Apple Silicon và Intel), Windows 10/11 64-bit và iOS 18 trở lên. Bản iOS chưa có trên App Store; bạn có thể cài qua TestFlight khi có, hoặc tự build bằng .NET MAUI trên máy Mac.",
      "Cùng dự án còn có một bot Telegram đi kèm, xem thêm trên GitHub.",
    ],
  },
];
