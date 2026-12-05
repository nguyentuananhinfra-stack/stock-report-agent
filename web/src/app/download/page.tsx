import type { Metadata } from "next";
import { Disclaimer } from "@/components/Disclaimer";
import { Icon } from "@/components/Icon";
import { PlatformCard } from "@/components/PlatformCard";
import { ButtonLink, Container } from "@/components/ui";
import { PLATFORMS, REQUIREMENTS } from "@/content/download";
import { RELEASES_URL, REPO_URL } from "@/content/site";

export const metadata: Metadata = {
  title: "Tải ứng dụng",
  description:
    "Tải Stock Report Agent cho macOS (Apple Silicon & Intel) và Windows 10/11. Hướng dẫn cài đặt, yêu cầu hệ thống và cách build từ mã nguồn.",
  openGraph: {
    title: "Tải Stock Report Agent",
    description: "Bản cho macOS, Windows và iOS. Hướng dẫn cài đặt từng nền tảng.",
  },
};

export default function DownloadPage() {
  return (
    <div className="relative isolate">
      <div aria-hidden="true" className="bg-grid absolute inset-x-0 top-0 -z-10 h-[32rem]" />
      <div
        aria-hidden="true"
        className="absolute top-[-10rem] left-1/2 -z-10 h-[28rem] w-[48rem] -translate-x-1/2 rounded-full bg-[radial-gradient(closest-side,rgb(91_140_255/0.22),transparent)] blur-2xl"
      />

      <Container className="pt-16 sm:pt-20">
        <header className="mx-auto max-w-2xl text-center">
          <p className="text-sm font-semibold tracking-wide text-primary uppercase">Tải ứng dụng</p>
          <h1 className="mt-3 text-4xl font-semibold tracking-tight text-balance text-fg sm:text-5xl">
            Cài Stock Report Agent
          </h1>
          <p className="mt-5 text-base leading-relaxed text-pretty text-muted sm:text-lg">
            Chọn nền tảng của bạn. Bản cài đặt được phát hành trên GitHub; ứng dụng chạy hoàn toàn trên thiết bị và
            không cần API key.
          </p>
          <p className="mt-4 text-sm text-muted">
            Xem tất cả bản phát hành và ghi chú thay đổi trên{" "}
            <a
              href={RELEASES_URL}
              target="_blank"
              rel="noopener noreferrer"
              className="font-medium text-primary underline-offset-4 hover:underline"
            >
              GitHub Releases
            </a>
            .
          </p>
        </header>

        <section aria-label="Bản tải theo nền tảng" className="mt-14 grid gap-5 lg:grid-cols-3">
          {PLATFORMS.map((p) => (
            <PlatformCard key={p.id} platform={p} />
          ))}
        </section>

        <div className="mt-16 grid gap-5 lg:grid-cols-2">
          <section aria-labelledby="req-title" className="rounded-2xl border border-line bg-surface/60 p-6 sm:p-8">
            <h2 id="req-title" className="flex items-center gap-2 text-xl font-semibold text-fg">
              <Icon name="memory" className="text-primary" />
              Yêu cầu hệ thống
            </h2>
            <dl className="mt-6 divide-y divide-line">
              {REQUIREMENTS.map((r) => (
                <div key={r.platform} className="grid gap-1 py-3 sm:grid-cols-[7rem_1fr] sm:gap-4">
                  <dt className="text-sm font-semibold text-fg">{r.platform}</dt>
                  <dd className="text-sm text-muted">{r.value}</dd>
                </div>
              ))}
            </dl>
          </section>

          <section aria-labelledby="src-title" className="rounded-2xl border border-line bg-surface/60 p-6 sm:p-8">
            <h2 id="src-title" className="flex items-center gap-2 text-xl font-semibold text-fg">
              <Icon name="terminal" className="text-accent" />
              Build từ mã nguồn
            </h2>
            <p className="mt-4 text-sm leading-relaxed text-muted">
              Ứng dụng viết bằng .NET MAUI. Cần cài .NET SDK kèm workload MAUI; với macOS và iOS cần thêm Xcode trên máy
              Mac. Lệnh build cụ thể cho từng nền tảng có trong README của repo.
            </p>
            <pre className="mt-5 overflow-x-auto rounded-xl border border-line bg-bg p-4 text-[13px] leading-relaxed text-fg">
              <code>
                {`git clone ${REPO_URL}.git
cd stock-report-agent
dotnet workload install maui`}
              </code>
            </pre>
            <ButtonLink href={REPO_URL} icon="code" variant="secondary" external className="mt-5">
              Mở repo trên GitHub
            </ButtonLink>
          </section>
        </div>

        <Disclaimer className="mt-10" />
      </Container>
    </div>
  );
}
