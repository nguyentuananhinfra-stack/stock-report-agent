import { FEATURES } from "@/content/features";
import { Container, IconTile, SectionHeading } from "./ui";

export function Features() {
  return (
    <section id="tinh-nang" aria-labelledby="features-title" className="py-20 sm:py-24">
      <Container>
        <SectionHeading
          id="features-title"
          eyebrow="Tính năng"
          title="Mọi thứ cần cho buổi sáng trước giờ giao dịch"
          description="Theo dõi danh mục, đọc tin và nắm diễn biến thị trường trong một báo cáo duy nhất."
        />
        <ul className="mt-14 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {FEATURES.map((f, i) => (
            <li
              key={f.title}
              className="group rounded-2xl border border-line bg-surface/60 p-6 transition-colors duration-200 hover:border-primary/40 hover:bg-surface"
            >
              <IconTile name={f.icon} tone={i % 3 === 1 ? "accent" : "primary"} />
              <h3 className="mt-5 text-lg font-semibold text-fg">{f.title}</h3>
              <p className="mt-2 text-[15px] leading-relaxed text-muted">{f.description}</p>
            </li>
          ))}
        </ul>
      </Container>
    </section>
  );
}
