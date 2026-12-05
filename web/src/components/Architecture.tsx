import { AI_PROVIDERS, ARCHITECTURE_BENEFITS, DATA_SOURCES } from "@/content/architecture";
import { Icon } from "./Icon";
import { Container, IconTile, SectionHeading } from "./ui";

function Connector({ label }: { label: string }) {
  return (
    <div className="flex flex-col items-center py-1" aria-hidden="true">
      <span className="h-5 w-px bg-gradient-to-b from-transparent to-primary/70" />
      <span className="flex items-center gap-1 rounded-full border border-line bg-bg px-2.5 py-0.5 text-[11px] text-muted">
        <Icon name="swap_vert" size={14} className="text-primary" />
        {label}
      </span>
      <span className="h-5 w-px bg-gradient-to-b from-primary/70 to-transparent" />
    </div>
  );
}

function DeviceDiagram() {
  return (
    <figure className="rounded-2xl border border-primary/30 bg-surface/70 p-5 shadow-[0_0_60px_-20px_rgb(91_140_255/0.5)] sm:p-6">
      <figcaption className="flex items-center gap-2 text-sm font-semibold text-fg">
        <Icon name="check_circle" size={20} filled className="text-up" />
        Cách Stock Report Agent hoạt động
      </figcaption>

      <div className="mt-6 flex flex-col items-stretch">
        <div className="rounded-xl border border-line bg-surface-2/70 p-4">
          <p className="flex items-center gap-2 text-sm font-semibold text-fg">
            <Icon name="database" size={20} className="text-primary" />
            Nguồn dữ liệu công khai
          </p>
          <ul className="mt-3 flex flex-wrap gap-1.5">
            {DATA_SOURCES.map((s) => (
              <li key={s.name} className="rounded-md border border-line bg-bg/60 px-2 py-1 text-xs text-muted" title={s.note}>
                {s.name}
              </li>
            ))}
          </ul>
        </div>

        <Connector label="giá, chỉ số, tin tức" />

        <div className="relative mx-auto w-full max-w-xs rounded-xl bg-gradient-to-br from-primary to-accent p-px">
          <div className="flex items-center gap-3 rounded-[11px] bg-surface px-4 py-3.5">
            <span className="flex size-10 items-center justify-center rounded-lg bg-primary/15 text-primary">
              <Icon name="devices" size={24} />
            </span>
            <div>
              <p className="text-sm font-semibold text-fg">Thiết bị của bạn</p>
              <p className="text-xs text-muted">Lấy dữ liệu, gọi AI, lưu danh mục</p>
            </div>
          </div>
        </div>

        <Connector label="phân tích, viết báo cáo" />

        <div className="rounded-xl border border-line bg-surface-2/70 p-4">
          <p className="flex items-center gap-2 text-sm font-semibold text-fg">
            <Icon name="neurology" size={20} className="text-accent" />
            Mô hình AI miễn phí, không cần key
          </p>
          <ul className="mt-3 flex flex-wrap gap-1.5">
            {AI_PROVIDERS.map((p) => (
              <li key={p} className="rounded-md border border-line bg-bg/60 px-2 py-1 text-xs text-muted">
                {p}
              </li>
            ))}
          </ul>
        </div>
      </div>
    </figure>
  );
}

function CentralServerDiagram() {
  return (
    <figure className="rounded-2xl border border-line bg-surface/40 p-5 sm:p-6">
      <figcaption className="flex items-center gap-2 text-sm font-semibold text-muted">
        <Icon name="cancel" size={20} filled className="text-down" />
        Không dùng mô hình máy chủ trung tâm
      </figcaption>

      <div className="mt-6 flex flex-col items-center" aria-hidden="true">
        <div className="flex gap-3">
          {["smartphone", "laptop_mac", "desktop_windows", "tablet_mac"].map((d) => (
            <span key={d} className="flex size-10 items-center justify-center rounded-lg border border-line bg-surface-2/60 text-muted">
              <Icon name={d} size={20} />
            </span>
          ))}
        </div>
        <div className="flex w-48 justify-between px-4">
          {[0, 1, 2, 3].map((i) => (
            <span key={i} className="h-8 w-px border-l border-dashed border-line" />
          ))}
        </div>
        <div className="relative flex items-center gap-3 rounded-xl border border-dashed border-line bg-surface-2/40 px-4 py-3 opacity-80">
          <Icon name="dns" size={24} className="text-muted" />
          <div>
            <p className="text-sm font-semibold text-muted line-through decoration-down decoration-2">Máy chủ chung</p>
            <p className="text-xs text-muted">Gom dữ liệu của mọi người</p>
          </div>
          <span className="absolute inset-x-2 top-1/2 h-0.5 -rotate-12 rounded-full bg-down/80" />
        </div>
      </div>

      <ul className="mt-6 space-y-2.5 text-sm text-muted">
        <li className="flex gap-2">
          <Icon name="remove" size={20} className="text-down" />
          Một máy chủ phục vụ tất cả dễ quá tải và chạm giới hạn request.
        </li>
        <li className="flex gap-2">
          <Icon name="remove" size={20} className="text-down" />
          Danh mục của mọi người bị gom về một nơi.
        </li>
      </ul>
    </figure>
  );
}

export function Architecture() {
  return (
    <section id="kien-truc" aria-labelledby="arch-title" className="relative py-20 sm:py-24">
      <div
        aria-hidden="true"
        className="absolute inset-x-0 top-1/3 -z-10 h-96 bg-[radial-gradient(50%_50%_at_30%_50%,rgb(91_140_255/0.10),transparent)]"
      />
      <Container>
        <SectionHeading
          id="arch-title"
          eyebrow="Chạy trên thiết bị của bạn"
          title="Không có máy chủ trung tâm đứng giữa"
          description="Mỗi thiết bị tự lấy dữ liệu thị trường và tự gọi mô hình AI. Không có máy chủ chung thu thập dữ liệu cho tất cả người dùng."
        />

        <div className="mt-14 grid items-start gap-5 lg:grid-cols-[1.25fr_1fr]">
          <DeviceDiagram />
          <CentralServerDiagram />
        </div>

        <ul className="mt-10 grid gap-4 md:grid-cols-3">
          {ARCHITECTURE_BENEFITS.map((b) => (
            <li key={b.title} className="rounded-2xl border border-line bg-surface/60 p-6">
              <IconTile name={b.icon} tone="up" />
              <h3 className="mt-4 font-semibold text-fg">{b.title}</h3>
              <p className="mt-2 text-[15px] leading-relaxed text-muted">{b.description}</p>
            </li>
          ))}
        </ul>
      </Container>
    </section>
  );
}
