# Stock Report Agent: ứng dụng .NET MAUI

Ứng dụng báo cáo cổ phiếu Việt Nam và Mỹ (Nasdaq/NYSE) chạy trên **macOS, Windows và iOS**.

Mỗi thiết bị **tự lấy dữ liệu và tự gọi mô hình AI**. Không có máy chủ trung gian, nên không có máy host nào phải gánh request của mọi người dùng hay bị hết giới hạn request.

## Cấu trúc

| Thư mục | Nội dung |
|---|---|
| `StockReport.Core/` | Thư viện .NET 10 dùng chung: lấy dữ liệu (VNDirect, SSI iBoard, Yahoo Finance, Google News, RSS), chọn mô hình AI và tự chuyển mô hình khi lỗi, chống bịa số liệu, chỉ báo kỹ thuật, logo, lưu trữ cục bộ. |
| `StockReport.App/` | Giao diện .NET MAUI: Tổng quan, Danh mục, Báo cáo (A–E), Tra cứu, Cài đặt. Icon chức năng dùng **Google Material Symbols**; mỗi cổ phiếu hiển thị **logo gốc của công ty**. |
| `StockReport.Core.Tests/` | Test offline, và test live chạy với `RUN_LIVE=1`. |
| `tools/` | `sync_beanbot_catalog.py` đọc (chỉ đọc) danh mục mô hình keyless của BeanBot. `subset_icons.sh` tạo lại font icon. |

## Yêu cầu

- .NET SDK 10.0.301 (được ghim trong `global.json`)
- `dotnet workload install maui`
- macOS và iOS: máy Mac có Xcode
- Windows: Windows 10 1809 trở lên, build trên máy Windows

## Build và chạy

```bash
# macOS (Mac Catalyst)
dotnet build StockReport.App -f net10.0-maccatalyst -t:Run

# iOS Simulator
dotnet build StockReport.App -f net10.0-ios -r iossimulator-arm64

# Windows (chạy trên máy Windows)
dotnet build StockReport.App -f net10.0-windows10.0.19041.0 -t:Run
```

Đóng gói bản phát hành:

```bash
# macOS: bản .app universal (Apple Silicon và Intel)
dotnet publish StockReport.App -f net10.0-maccatalyst -c Release -p:CreatePackage=false

# Windows: thư mục chạy trực tiếp (không cần MSIX)
dotnet publish StockReport.App -f net10.0-windows10.0.19041.0 -c Release -p:WindowsPackageType=None
```

**Bản cài qua GitHub Actions:** workflow `.github/workflows/release.yml` build trên máy Windows và macOS của GitHub rồi đăng `StockReportAgent-Windows-x64.zip` và `StockReportAgent-macOS.zip` lên trang Releases. Nút tải trên website trỏ đúng vào hai file này.

```bash
git tag v1.0.0 && git push origin v1.0.0   # tạo bản phát hành
```

Muốn build thử mà không phát hành: vào tab Actions → "Release apps" → Run workflow. File zip nằm ở mục Artifacts.

Bản iOS cài lên iPhone thật hoặc phát hành qua TestFlight cần tài khoản Apple Developer và chứng chỉ ký.

## Test

```bash
dotnet test StockReport.Core.Tests                    # offline
RUN_LIVE=1 dotnet test StockReport.Core.Tests -l "console;verbosity=detailed"   # gọi nguồn thật và AI thật
```

## Dữ liệu được lưu ở đâu

Danh mục, cài đặt, báo cáo, tình trạng mô hình AI và bộ nhớ đệm logo đều lưu trong thư mục dữ liệu riêng của ứng dụng (`FileSystem.AppDataDirectory`). Đường dẫn cụ thể hiện ở mục Cài đặt. Khi tạo báo cáo, ứng dụng gửi mã cổ phiếu, số liệu và tiêu đề tin cần phân tích tới mô hình AI.

## Mô hình AI

Ứng dụng dùng các nhà cung cấp tương thích OpenAI, không cần API key, lấy từ danh mục của BeanBot (chỉ đọc, không sửa cấu hình BeanBot). Mô hình được chọn theo từng tác vụ (đánh giá tin, phân tích tổng hợp, nghiên cứu doanh nghiệp). Khi một mô hình hết hạn mức hoặc lỗi, ứng dụng tự chuyển sang mô hình hoặc nhà cung cấp khác.

Cập nhật danh mục mô hình:

```bash
python3 tools/sync_beanbot_catalog.py
```

## Lưu ý

Báo cáo chỉ mang tính tham khảo, không phải khuyến nghị đầu tư. AI chỉ được dùng số liệu và tin có trong dữ liệu đầu vào. Câu chứa con số hoặc ngày tháng không có trong nguồn sẽ bị loại, và mọi tin đều kèm link bài gốc.
