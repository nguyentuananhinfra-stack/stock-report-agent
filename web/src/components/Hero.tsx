import { AppPreview } from "./AppPreview";
import { Icon } from "./Icon";
import { ButtonLink, Container } from "./ui";

export function Hero() {
  return (
    <section aria-labelledby="hero-title" className="relative isolate overflow-hidden pt-16 pb-20 sm:pt-24 sm:pb-28">
      <div aria-hidden="true" className="bg-grid absolute inset-0 -z-10" />
      <div
        aria-hidden="true"
        className="absolute top-[-12rem] left-1/2 -z-10 h-[36rem] w-[56rem] -translate-x-1/2 rounded-full bg-[radial-gradient(closest-side,rgb(91_140_255/0.28),rgb(139_92_246/0.14)_55%,transparent)] blur-2xl"
      />

      <Container>
        <div className="mx-auto max-w-3xl text-center">
          <p className="inline-flex items-center gap-2 rounded-full border border-line bg-surface/70 px-3.5 py-1.5 text-xs font-medium text-muted sm:text-sm">
            <Icon name="auto_awesome" size={18} className="text-accent" />
            Cổ phiếu Việt Nam và Mỹ<span className="hidden sm:inline"> · macOS, Windows, iOS</span>
          </p>
          <h1
            id="hero-title"
            className="mt-6 text-4xl leading-[1.12] font-semibold tracking-tight text-balance text-fg sm:text-5xl lg:text-6xl"
          >
            Báo cáo cổ phiếu mỗi ngày, <span className="text-gradient">do AI soạn ngay trên máy bạn</span>
          </h1>
          <p className="mx-auto mt-6 max-w-2xl text-base leading-relaxed text-pretty text-muted sm:text-lg">
            Stock Report Agent tổng hợp giá, tin tức và sự kiện của danh mục bạn theo dõi rồi viết thành một báo cáo
            ngắn gọn, có dẫn nguồn. Không cần API key, không qua máy chủ trung gian.
          </p>
          <div className="mt-9 flex flex-col items-stretch justify-center gap-3 sm:flex-row sm:items-center">
            <ButtonLink href="/download" icon="download" size="lg">
              Tải ứng dụng
            </ButtonLink>
            <ButtonLink href="/#tinh-nang" icon="arrow_downward" variant="secondary" size="lg">
              Xem tính năng
            </ButtonLink>
          </div>
          <ul className="mt-7 flex flex-wrap items-center justify-center gap-x-5 gap-y-2 text-sm text-muted">
            <li className="inline-flex items-center gap-1.5">
              <Icon name="key_off" size={18} className="text-up" /> Không cần API key
            </li>
            <li className="inline-flex items-center gap-1.5">
              <Icon name="link" size={18} className="text-up" /> Mọi tin có nguồn
            </li>
            <li className="inline-flex items-center gap-1.5">
              <Icon name="lock" size={18} className="text-up" /> Danh mục lưu trên máy
            </li>
          </ul>
        </div>

        <div className="mx-auto mt-16 max-w-5xl sm:mt-20">
          <AppPreview />
        </div>
      </Container>
    </section>
  );
}
