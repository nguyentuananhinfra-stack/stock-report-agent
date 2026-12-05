import { TRUST_RULES } from "@/content/trust";
import { Icon } from "./Icon";
import { Container, SectionHeading } from "./ui";

export function Trust() {
  return (
    <section id="do-tin-cay" aria-labelledby="trust-title" className="py-20 sm:py-24">
      <Container>
        <div className="grid gap-12 lg:grid-cols-[1fr_1.3fr] lg:gap-16">
          <div className="lg:sticky lg:top-24 lg:self-start">
            <SectionHeading
              id="trust-title"
              align="left"
              eyebrow="Độ chính xác"
              title="Số liệu từ dữ liệu, không phải từ trí tưởng tượng của AI"
              description="AI chỉ viết phần nhận định. Mọi con số đều đến từ nguồn dữ liệu hoặc do code tính, và có thể kiểm tra lại."
            />
            <div className="mt-8 rounded-2xl border border-line bg-surface/60 p-5">
              <p className="text-xs font-medium tracking-wide text-muted uppercase">Ví dụ nhãn giá trong báo cáo</p>
              <div className="mt-3 flex flex-wrap gap-2 text-xs font-medium" aria-label="Các nhãn trạng thái giá">
                <span className="inline-flex items-center gap-1 rounded-md bg-up/12 px-2 py-1 text-up">
                  <Icon name="radio_button_checked" size={14} /> Trong phiên
                </span>
                <span className="inline-flex items-center gap-1 rounded-md bg-primary/12 px-2 py-1 text-primary">
                  <Icon name="schedule" size={14} /> Giá trễ
                </span>
                <span className="inline-flex items-center gap-1 rounded-md bg-surface-2 px-2 py-1 text-fg">
                  <Icon name="event_available" size={14} /> Giá đóng cửa
                </span>
              </div>
              <p className="mt-3 text-xs text-muted">Luôn kèm ngày của phiên giao dịch.</p>
            </div>
          </div>

          <ul className="grid gap-4 sm:grid-cols-2">
            {TRUST_RULES.map((r, i) => (
              <li
                key={r.title}
                className={`rounded-2xl border border-line bg-surface/60 p-6 ${i === TRUST_RULES.length - 1 ? "sm:col-span-2" : ""}`}
              >
                <span className="inline-flex size-10 items-center justify-center rounded-xl bg-up/12 text-up ring-1 ring-up/25 ring-inset">
                  <Icon name={r.icon} size={22} />
                </span>
                <h3 className="mt-4 font-semibold text-fg">{r.title}</h3>
                <p className="mt-2 text-[15px] leading-relaxed text-muted">{r.description}</p>
              </li>
            ))}
          </ul>
        </div>
      </Container>
    </section>
  );
}
