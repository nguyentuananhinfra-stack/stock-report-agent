// Số liệu MẪU cho giao diện minh họa trên trang chủ. Không phải dữ liệu thị trường thật.

export type PreviewIndex = { name: string; value: string; change: number; spark: number[] };
export type PreviewStock = {
  ticker: string;
  name: string;
  exchange: string;
  price: string;
  change: number;
  priceLabel: string;
  spark: number[];
};

export const PREVIEW_NAV = [
  { icon: "summarize", label: "Báo cáo hôm nay", active: true },
  { icon: "star", label: "Danh mục" },
  { icon: "monitoring", label: "Thị trường" },
  { icon: "notifications", label: "Cảnh báo giá" },
  { icon: "history", label: "Lịch sử" },
  { icon: "settings", label: "Cài đặt" },
];

export const PREVIEW_INDICES: PreviewIndex[] = [
  { name: "VN-Index", value: "1.268,45", change: 0.62, spark: [4, 5, 4.6, 5.4, 5.2, 6, 5.8, 6.6, 6.4, 7.2] },
  { name: "VN30", value: "1.332,10", change: 0.48, spark: [5, 4.8, 5.3, 5.1, 5.7, 5.5, 6.1, 6, 6.4, 6.7] },
  { name: "S&P 500", value: "6.012,30", change: -0.21, spark: [7, 7.3, 6.9, 7.1, 6.6, 6.8, 6.4, 6.5, 6.2, 6.1] },
  { name: "Nasdaq", value: "19.480,90", change: 0.35, spark: [5, 5.4, 5.1, 5.6, 5.3, 5.9, 5.7, 6.2, 6.1, 6.4] },
];

export const PREVIEW_STOCKS: PreviewStock[] = [
  {
    ticker: "FPT",
    name: "CTCP FPT",
    exchange: "HOSE",
    price: "118.500",
    change: 1.28,
    priceLabel: "Đóng cửa",
    spark: [3, 3.4, 3.2, 3.9, 3.7, 4.3, 4.1, 4.8, 4.6, 5.2, 5.5],
  },
  {
    ticker: "HPG",
    name: "Tập đoàn Hòa Phát",
    exchange: "HOSE",
    price: "26.350",
    change: -0.75,
    priceLabel: "Đóng cửa",
    spark: [5.5, 5.2, 5.4, 4.9, 5.1, 4.6, 4.8, 4.4, 4.5, 4.1, 4],
  },
  {
    ticker: "VCB",
    name: "Vietcombank",
    exchange: "HOSE",
    price: "92.100",
    change: 0.33,
    priceLabel: "Đóng cửa",
    spark: [4, 4.2, 4.1, 4.4, 4.2, 4.5, 4.3, 4.6, 4.5, 4.7, 4.8],
  },
  {
    ticker: "NVDA",
    name: "NVIDIA",
    exchange: "Nasdaq",
    price: "$142,30",
    change: 2.15,
    priceLabel: "Giá trễ",
    spark: [3, 3.5, 3.3, 4, 4.4, 4.2, 4.9, 5.3, 5.1, 5.8, 6.2],
  },
  {
    ticker: "AAPL",
    name: "Apple",
    exchange: "Nasdaq",
    price: "$229,80",
    change: -0.42,
    priceLabel: "Giá trễ",
    spark: [5, 5.3, 5.1, 5.4, 5.2, 5, 5.1, 4.8, 4.9, 4.7, 4.6],
  },
];

export const PREVIEW_AI_NOTES = [
  { tone: "up" as const, text: "FPT: tin hợp đồng mới, đánh giá tác động tích cực.", source: "CafeF" },
  { tone: "down" as const, text: "HPG: khối lượng thấp hơn trung bình 20 phiên.", source: "Tính từ dữ liệu giá" },
  { tone: "neutral" as const, text: "VCB: sắp có sự kiện doanh nghiệp, xem mục D.", source: "SSI iBoard" },
];
