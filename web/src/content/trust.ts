export type TrustRule = { icon: string; title: string; description: string };

export const TRUST_RULES: TrustRule[] = [
  {
    icon: "link",
    title: "Mọi tin đều có nguồn",
    description: "Mỗi tin tức trong báo cáo đều kèm đường dẫn đến bài gốc để bạn tự kiểm tra.",
  },
  {
    icon: "calculate",
    title: "Chỉ báo do code tính",
    description:
      "Giá, MA20/MA50, RSI, khối lượng so với trung bình 20 phiên được tính bằng code, không để AI tự đưa ra.",
  },
  {
    icon: "fact_check",
    title: "Lọc số liệu không có nguồn",
    description: "Câu nào của AI chứa con số không có trong dữ liệu gốc sẽ bị loại khỏi báo cáo.",
  },
  {
    icon: "schedule",
    title: "Ghi rõ trạng thái giá",
    description: "Mỗi mức giá được gắn nhãn trong phiên, giá trễ hoặc giá đóng cửa, kèm ngày giao dịch.",
  },
  {
    icon: "report",
    title: "Nói rõ khi thiếu dữ liệu",
    description: "Nếu không lấy được dữ liệu, báo cáo ghi rõ điều đó thay vì đoán hay bỏ qua.",
  },
];
