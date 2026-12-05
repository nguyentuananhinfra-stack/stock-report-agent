import { PREVIEW_AI_NOTES, PREVIEW_INDICES, PREVIEW_NAV, PREVIEW_STOCKS } from "@/content/preview";
import { Icon } from "./Icon";
import { Sparkline } from "./Sparkline";

function formatChange(v: number) {
  const sign = v > 0 ? "+" : v < 0 ? "−" : "";
  return `${sign}${Math.abs(v).toFixed(2).replace(".", ",")}%`;
}

function ChangePill({ value }: { value: number }) {
  const up = value >= 0;
  return (
    <span
      className={`inline-flex items-center gap-0.5 rounded-md px-1.5 py-0.5 text-xs font-semibold tabular-nums ${
        up ? "bg-up/12 text-up" : "bg-down/12 text-down"
      }`}
    >
      <Icon name={up ? "arrow_drop_up" : "arrow_drop_down"} size={18} className="-mx-1" />
      {formatChange(value)}
    </span>
  );
}

/** Mô phỏng cửa sổ ứng dụng bằng HTML/CSS. Số liệu là dữ liệu mẫu. */
export function AppPreview() {
  return (
    <figure className="relative">
      <div
        aria-hidden="true"
        className="pointer-events-none absolute -inset-x-6 -inset-y-8 -z-10 rounded-[2.5rem] bg-[radial-gradient(60%_60%_at_50%_40%,rgb(91_140_255/0.22),transparent_70%)] blur-2xl"
      />
      <div
        role="img"
        aria-label="Minh họa giao diện Stock Report Agent: thanh bên với các mục Báo cáo, Danh mục, Thị trường; thẻ chỉ số VN-Index, VN30, S&P 500, Nasdaq; bảng danh mục gồm FPT, HPG, VCB, NVDA, AAPL với giá và phần trăm thay đổi."
        className="overflow-hidden rounded-2xl border border-line bg-surface shadow-[0_30px_80px_-20px_rgb(0_0_0/0.7)] ring-1 ring-white/5"
      >
        {/* Thanh tiêu đề cửa sổ */}
        <div className="flex h-10 items-center gap-3 border-b border-line bg-surface-2/60 px-4">
          <div className="flex gap-1.5">
            <span className="size-3 rounded-full bg-[#FF5F57]" />
            <span className="size-3 rounded-full bg-[#FEBC2E]" />
            <span className="size-3 rounded-full bg-[#28C840]" />
          </div>
          <p className="flex-1 truncate text-center text-xs font-medium text-muted">Stock Report Agent</p>
          <Icon name="dark_mode" size={18} className="text-muted" />
        </div>

        <div className="flex min-h-0">
          {/* Thanh bên */}
          <aside className="hidden w-14 shrink-0 flex-col gap-1 border-r border-line bg-bg/40 p-2 sm:flex lg:w-48">
            {PREVIEW_NAV.map((item) => (
              <div
                key={item.label}
                className={`flex items-center gap-3 rounded-lg px-2.5 py-2 text-[13px] ${
                  item.active ? "bg-primary/15 text-primary" : "text-muted"
                }`}
              >
                <Icon name={item.icon} size={20} filled={item.active} />
                <span className="hidden truncate lg:inline">{item.label}</span>
              </div>
            ))}
          </aside>

          {/* Nội dung chính */}
          <div className="min-w-0 flex-1 p-3 sm:p-5">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="min-w-0">
                <p className="text-sm font-semibold text-fg sm:text-base">Báo cáo hôm nay</p>
                <p className="mt-0.5 flex items-center gap-1 text-[11px] text-muted">
                  <Icon name="schedule" size={14} />
                  Giá đóng cửa · phiên 04/12
                </p>
              </div>
              <span className="inline-flex items-center gap-1.5 rounded-lg bg-primary px-2.5 py-1.5 text-xs font-semibold text-bg">
                <Icon name="auto_awesome" size={16} />
                Tạo báo cáo
              </span>
            </div>

            {/* Thẻ chỉ số */}
            <div className="mt-4 grid grid-cols-2 gap-2 sm:gap-3 md:grid-cols-4">
              {PREVIEW_INDICES.map((idx) => (
                <div key={idx.name} className="rounded-xl border border-line bg-surface-2/60 p-2.5 sm:p-3">
                  <div className="flex items-center justify-between gap-1">
                    <p className="truncate text-[11px] font-medium text-muted">{idx.name}</p>
                    <Sparkline id={`idx-${idx.name}`} data={idx.spark} up={idx.change >= 0} width={40} height={16} />
                  </div>
                  <p className="mt-1 text-sm font-semibold text-fg tabular-nums sm:text-base">{idx.value}</p>
                  <p className={`text-[11px] font-semibold tabular-nums ${idx.change >= 0 ? "text-up" : "text-down"}`}>
                    {formatChange(idx.change)}
                  </p>
                </div>
              ))}
            </div>

            <div className="mt-4 grid gap-3 lg:grid-cols-[1fr_15rem]">
              {/* Bảng danh mục */}
              <div className="overflow-hidden rounded-xl border border-line">
                <div className="flex items-center justify-between gap-2 border-b border-line bg-surface-2/40 px-3 py-2">
                  <p className="flex items-center gap-1.5 text-xs font-semibold text-fg">
                    <Icon name="star" size={16} filled className="text-primary" />
                    Danh mục theo dõi
                  </p>
                  <div className="hidden gap-1 text-[11px] sm:flex">
                    <span className="rounded-md bg-primary/15 px-2 py-0.5 text-primary">Tất cả</span>
                    <span className="rounded-md px-2 py-0.5 text-muted">Ngân hàng</span>
                    <span className="rounded-md px-2 py-0.5 text-muted">Công nghệ</span>
                  </div>
                </div>
                <ul className="divide-y divide-line/70">
                  {PREVIEW_STOCKS.map((s) => (
                    <li key={s.ticker} className="flex items-center gap-2.5 px-3 py-2 sm:gap-3">
                      <span className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-surface-2 text-[10px] font-bold tracking-tight text-fg ring-1 ring-line">
                        {s.ticker}
                      </span>
                      <div className="min-w-0 flex-1">
                        <p className="text-[13px] font-semibold text-fg">{s.ticker}</p>
                        <p className="truncate text-[11px] text-muted">
                          {s.name} · {s.exchange}
                        </p>
                      </div>
                      <Sparkline
                        id={`row-${s.ticker}`}
                        data={s.spark}
                        up={s.change >= 0}
                        width={64}
                        height={24}
                        className="hidden sm:block"
                      />
                      <div className="text-right sm:w-[5.5rem]">
                        <p className="text-[13px] font-semibold text-fg tabular-nums">{s.price}</p>
                        <p className="text-[10px] text-muted">{s.priceLabel}</p>
                      </div>
                      <div className="w-[4.5rem] text-right">
                        <ChangePill value={s.change} />
                      </div>
                    </li>
                  ))}
                </ul>
              </div>

              {/* Ghi chú phân tích AI */}
              <div className="hidden rounded-xl border border-line bg-surface-2/40 p-3 md:block">
                <p className="flex items-center gap-1.5 text-xs font-semibold text-fg">
                  <Icon name="psychology" size={16} className="text-accent" />
                  Phân tích AI
                </p>
                <ul className="mt-2.5 space-y-2.5">
                  {PREVIEW_AI_NOTES.map((n) => (
                    <li key={n.text} className="flex gap-2">
                      <span
                        className={`mt-1.5 size-1.5 shrink-0 rounded-full ${
                          n.tone === "up" ? "bg-up" : n.tone === "down" ? "bg-down" : "bg-muted"
                        }`}
                      />
                      <div className="min-w-0">
                        <p className="text-[11.5px] leading-snug text-fg/90">{n.text}</p>
                        <p className="mt-0.5 flex items-center gap-1 text-[10px] text-primary">
                          <Icon name="link" size={12} />
                          {n.source}
                        </p>
                      </div>
                    </li>
                  ))}
                </ul>
              </div>
            </div>
          </div>
        </div>
      </div>
      <figcaption className="mt-3 text-center text-xs text-muted">Giao diện minh họa · số liệu mẫu, không phải dữ liệu thật</figcaption>
    </figure>
  );
}
