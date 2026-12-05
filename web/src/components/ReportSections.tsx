import { REPORT_SECTIONS } from "@/content/report";
import { Icon } from "./Icon";
import { Container, SectionHeading } from "./ui";

export function ReportSections() {
  return (
    <section id="bao-cao" aria-labelledby="report-title" className="py-20 sm:py-24">
      <Container>
        <SectionHeading
          id="report-title"
          eyebrow="Báo cáo hằng ngày"
          title="Năm phần, đi từ thị trường đến danh mục của bạn"
          description="Mỗi báo cáo có cấu trúc cố định để bạn biết cần nhìn vào đâu."
        />
        <ol className="mt-14 grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
          {REPORT_SECTIONS.map((s) => (
            <li key={s.letter} className="relative flex flex-col rounded-2xl border border-line bg-surface/60 p-5">
              <div className="flex items-center justify-between">
                <span className="flex size-10 items-center justify-center rounded-xl bg-gradient-to-br from-primary to-accent text-lg font-bold text-white">
                  {s.letter}
                </span>
                <Icon name={s.icon} size={22} className="text-muted" />
              </div>
              <h3 className="mt-4 font-semibold text-fg">{s.title}</h3>
              <ul className="mt-3 space-y-2 text-sm text-muted">
                {s.items.map((it) => (
                  <li key={it} className="flex gap-2">
                    <span aria-hidden="true" className="mt-2 size-1 shrink-0 rounded-full bg-primary" />
                    <span>{it}</span>
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ol>
      </Container>
    </section>
  );
}
