import type { Platform } from "@/content/download";
import { Icon } from "./Icon";

export function PlatformCard({ platform: p }: { platform: Platform }) {
  const titleId = `platform-${p.id}`;
  return (
    <article
      aria-labelledby={titleId}
      className="flex flex-col rounded-2xl border border-line bg-surface/70 p-6 transition-colors hover:border-primary/40 sm:p-7"
    >
      <div className="flex items-center gap-4">
        <span className="flex size-12 items-center justify-center rounded-xl bg-gradient-to-br from-primary/20 to-accent/20 text-fg ring-1 ring-line ring-inset">
          <Icon name={p.icon} size={28} />
        </span>
        <div>
          <h2 id={titleId} className="text-xl font-semibold text-fg">
            {p.name}
          </h2>
          <p className="text-sm text-muted">{p.tagline}</p>
        </div>
      </div>

      <ul className="mt-5 flex flex-wrap gap-1.5" aria-label={`Thông số ${p.name}`}>
        {p.specs.map((s) => (
          <li key={s} className="rounded-md border border-line bg-bg/50 px-2 py-1 text-xs text-muted">
            {s}
          </li>
        ))}
      </ul>

      <div className="mt-6 flex flex-col gap-2.5">
        {p.actions.map((a) => (
          <a
            key={a.label}
            href={a.href}
            target={a.href.includes("/download/") ? undefined : "_blank"}
            rel="noopener noreferrer"
            className={`inline-flex h-11 items-center justify-center gap-2 rounded-xl px-4 text-sm font-semibold transition-colors ${
              a.primary
                ? "bg-primary text-bg hover:bg-primary-hover"
                : "border border-line bg-surface-2/60 text-fg hover:border-primary/60"
            }`}
          >
            <Icon name={a.icon} size={20} />
            {a.label}
          </a>
        ))}
        {p.note && <p className="text-center text-xs text-muted">{p.note}</p>}
      </div>

      <div className="mt-7 border-t border-line pt-6">
        <h3 className="text-sm font-semibold text-fg">Cài đặt</h3>
        <ol className="mt-4 space-y-4">
          {p.steps.map((s, i) => (
            <li key={s.title} className="flex gap-3">
              <span className="flex size-6 shrink-0 items-center justify-center rounded-full bg-primary/15 text-xs font-semibold text-primary">
                {i + 1}
              </span>
              <div>
                <p className="text-sm font-medium text-fg">{s.title}</p>
                <p className="mt-1 text-sm leading-relaxed text-muted">{s.text}</p>
              </div>
            </li>
          ))}
        </ol>
      </div>
    </article>
  );
}
