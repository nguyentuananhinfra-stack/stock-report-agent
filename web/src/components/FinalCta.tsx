import { REPO_URL } from "@/content/site";
import { ButtonLink, Container } from "./ui";

export function FinalCta() {
  return (
    <section aria-labelledby="cta-title" className="py-16 sm:py-20">
      <Container>
        <div className="relative isolate overflow-hidden rounded-3xl border border-line bg-surface px-6 py-14 text-center sm:px-12 sm:py-16">
          <div
            aria-hidden="true"
            className="absolute inset-0 -z-10 bg-[radial-gradient(60%_80%_at_50%_0%,rgb(91_140_255/0.25),transparent_70%),radial-gradient(40%_60%_at_90%_100%,rgb(139_92_246/0.2),transparent_70%)]"
          />
          <h2 id="cta-title" className="text-3xl font-semibold tracking-tight text-balance text-fg sm:text-4xl">
            Bắt đầu với báo cáo đầu tiên
          </h2>
          <p className="mx-auto mt-4 max-w-xl text-base text-pretty text-muted sm:text-lg">
            Tải ứng dụng, thêm vài mã bạn quan tâm và để AI tổng hợp phần còn lại.
          </p>
          <div className="mt-8 flex flex-col items-stretch justify-center gap-3 sm:flex-row sm:items-center">
            <ButtonLink href="/download" icon="download" size="lg">
              Tải ứng dụng
            </ButtonLink>
            <ButtonLink href={REPO_URL} icon="code" variant="secondary" size="lg" external>
              Xem mã nguồn
            </ButtonLink>
          </div>
        </div>
      </Container>
    </section>
  );
}
