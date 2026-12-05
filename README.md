# StockBot — AI nghiên cứu chứng khoán qua Telegram

Bot tự động thu thập dữ liệu, tìm tin tức, phân tích bằng AI và gửi báo cáo chứng khoán hằng ngày qua Telegram.
Hỗ trợ **cổ phiếu Việt Nam (HOSE/HNX/UPCoM)** và **Mỹ (Nasdaq/NYSE)**.

## AI: model không cần key từ BeanBot

- Đọc danh sách provider trong `BeanBot.Forms/Resources/Raw/cloud-providers.json` (chỉ đọc, không sửa BeanBot; bản sao lưu ở `data/beanbot-catalog-copy.json`).
- Chọn các provider có `keyRequirement: optional` (hiện có: OpenCode Zen, Kilo Code, OVHcloud), áp dụng `keylessModelFilter` như BeanBot, rồi hỏi `/models` của từng provider để biết model nào đang có.
- Mỗi nhiệm vụ xếp hạng model riêng: **analysis** (model lớn, có reasoning), **research** (context dài), **news** (nhanh). Không cố định một model.
- Model lỗi, hết quota, bị giới hạn lượt gọi hay trả JSON hỏng thì tự chuyển model khác. Sức khỏe từng model lưu ở `data/model_health.json`. Lỗi giới hạn chung của provider làm cả provider tạm nghỉ.

## Nguồn dữ liệu (công khai)

| Dữ liệu | Việt Nam | Mỹ |
|---|---|---|
| Giá, khối lượng, lịch sử | VNDirect finfo (đóng cửa), SSI iBoard (trong phiên) | Yahoo Finance |
| Chỉ số | VN-Index, VN30, HNX, UPCoM | S&P 500, Nasdaq Composite, Nasdaq 100, Dow, Nikkei, Hang Seng, USD Index, vàng, dầu |
| Tài chính, KQKD quý | VNDirect (P/E, P/B, ROE, EPS, doanh thu, LNST) | Yahoo Finance |
| Sự kiện | VNDirect (quyền, cổ tức, phát hành) | Yahoo (ngày công bố KQKD, cổ tức) |
| Tin tức | Google News, CafeF, VnExpress, Vietstock | Yahoo Finance, Google News |

## Chống bịa thông tin

- Mọi số liệu giá/kỹ thuật (MA20/50, RSI, khối lượng so với TB20, biến động bất thường) do **code** tính, không do AI.
- AI chỉ trích dẫn tin bằng mã (N1, M2…); **đường link do code gắn**, AI không thể bịa URL. Mã tin hoặc mã cổ phiếu lạ bị loại.
- Câu nào của AI chứa số liệu hay ngày tháng không có trong dữ liệu đầu vào thì bị xóa.
- Mỗi giá ghi rõ: *trong phiên* / *trễ* / *đóng cửa phiên dd/mm*, kèm nguồn. Dữ liệu cũ hơn 5 ngày bị gắn ⚠️.
- Nếu không lấy được dữ liệu hoặc mọi model AI lỗi, báo cáo ghi rõ. Phần số liệu và tin tức vẫn được gửi.

## Cài đặt

```bash
cd ~/Desktop/Projects/StockBot
python3 -m venv .venv && .venv/bin/pip install -r requirements.txt
cp .env.example .env   # rồi điền TELEGRAM_BOT_TOKEN
```

1. Mở @BotFather trên Telegram → `/newbot` → dán token vào `TELEGRAM_BOT_TOKEN` trong `.env`.
   Dùng **bot mới**: một token chỉ cho một chương trình nhận tin (polling) tại một thời điểm.
2. Chạy `.venv/bin/python -m stockbot run`, nhắn `/start` cho bot: bot trả về Chat ID.
3. Điền Chat ID vào `TELEGRAM_ALLOWED_CHAT_IDS`, chạy lại. Chỉ các chat trong danh sách mới dùng được bot.
4. Chạy nền và tự khởi động cùng máy (macOS): `scripts/install-launchd.sh`.

## Lệnh Telegram

| Lệnh | Việc |
|---|---|
| `/report` | Báo cáo ngay |
| `/stock FPT` (hoặc chỉ gửi `FPT`) | Giá, xu hướng, chỉ số tài chính, tin mới + đánh giá |
| `/analyze NVDA` | AI nghiên cứu doanh nghiệp và tin 14 ngày |
| `/history`, `/history 2026-12-04` | Xem lại báo cáo cũ |
| `/add FPT,HPG [nhóm]`, `/remove FPT`, `/list [nhóm]`, `/groups`, `/group FPT Công nghệ` | Quản lý danh sách theo dõi |
| `/note FPT …` | Ghi chú riêng cho từng mã (hiện trong báo cáo) |
| `/alert FPT 3`, `/alert off FPT`, `/alerts` | Cảnh báo khi mã biến động ≥ 3% trong phiên |
| `/daily on/off` | Bật/tắt báo cáo tự động |
| `/models`, `/status` | Trạng thái model AI và bot |

Mã trùng giữa hai thị trường: mã 3 ký tự tìm sàn VN trước, mã dài hơn tìm Mỹ trước; ép thị trường bằng `ABC:US` / `ABC:VN`.

## Lịch và độ tin cậy

- Gửi lúc `REPORT_TIME` (mặc định 16:00, T2–T6, giờ Việt Nam: sau khi sàn VN đóng cửa; giá Mỹ là phiên đóng cửa gần nhất).
- Mỗi báo cáo thử tối đa 3 lần, gửi Telegram có retry. Mỗi ngày chỉ gửi **một** báo cáo tự động (lưu trong SQLite).
- Máy ngủ hoặc bot khởi động lại sau giờ gửi: bot tự gửi bù báo cáo còn thiếu trong ngày.
- Log: `data/logs/stockbot.log`. Báo cáo lưu trong `data/stockbot.db` và `data/reports/`.

## Chạy thử không cần Telegram

```bash
.venv/bin/python -m stockbot report FPT HPG NVDA AAPL   # in báo cáo ra màn hình
.venv/bin/python -m stockbot stock VCB
.venv/bin/python -m stockbot research NVDA
.venv/bin/python -m stockbot models --probe             # thử các model không cần key
.venv/bin/python -m pytest -q tests
```

> Nhận định AI chỉ mang tính tham khảo, không đảm bảo lợi nhuận và không thay thế quyết định đầu tư của người dùng.
