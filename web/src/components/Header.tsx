"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { NAV_LINKS, REPO_URL, SITE } from "@/content/site";
import { Icon } from "./Icon";
import { LogoMark } from "./Logo";

export function Header() {
  const [open, setOpen] = useState(false);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") setOpen(false);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);

  return (
    <header className="sticky top-0 z-50 border-b border-line/70 bg-bg/80 backdrop-blur-xl">
      <div className="mx-auto flex h-16 w-full max-w-6xl items-center justify-between gap-4 px-5 sm:px-6 lg:px-8">
        <Link href="/" className="flex items-center gap-2.5 font-semibold text-fg" aria-label={`${SITE.name} – Trang chủ`}>
          <LogoMark size={30} />
          <span className="text-[15px] tracking-tight">{SITE.name}</span>
        </Link>

        <nav aria-label="Điều hướng chính" className="hidden md:block">
          <ul className="flex items-center gap-1">
            {NAV_LINKS.map((l) => (
              <li key={l.href}>
                <Link
                  href={l.href}
                  className="rounded-lg px-3 py-2 text-sm text-muted transition-colors hover:bg-surface-2 hover:text-fg"
                >
                  {l.label}
                </Link>
              </li>
            ))}
          </ul>
        </nav>

        <div className="flex items-center gap-2">
          <a
            href={REPO_URL}
            target="_blank"
            rel="noopener noreferrer"
            className="hidden items-center gap-1.5 rounded-lg px-3 py-2 text-sm text-muted transition-colors hover:bg-surface-2 hover:text-fg sm:inline-flex"
          >
            <Icon name="code" size={20} />
            GitHub
          </a>
          <Link
            href="/download"
            className="hidden h-9 items-center gap-1.5 rounded-xl bg-primary px-3.5 text-sm font-semibold text-bg transition-colors hover:bg-primary-hover sm:inline-flex"
          >
            <Icon name="download" size={20} />
            Tải ứng dụng
          </Link>
          <button
            type="button"
            className="inline-flex size-10 items-center justify-center rounded-xl text-fg hover:bg-surface-2 md:hidden"
            aria-expanded={open}
            aria-controls="mobile-menu"
            aria-label={open ? "Đóng menu" : "Mở menu"}
            onClick={() => setOpen((v) => !v)}
          >
            <Icon name={open ? "close" : "menu"} />
          </button>
        </div>
      </div>

      <div id="mobile-menu" hidden={!open} className="border-t border-line/70 bg-bg md:hidden">
        <nav aria-label="Điều hướng trên di động" className="mx-auto max-w-6xl px-5 py-3">
          <ul className="flex flex-col">
            {NAV_LINKS.map((l) => (
              <li key={l.href}>
                <Link
                  href={l.href}
                  onClick={() => setOpen(false)}
                  className="block rounded-lg px-3 py-3 text-base text-fg hover:bg-surface-2"
                >
                  {l.label}
                </Link>
              </li>
            ))}
            <li>
              <a
                href={REPO_URL}
                target="_blank"
                rel="noopener noreferrer"
                className="flex items-center gap-2 rounded-lg px-3 py-3 text-base text-fg hover:bg-surface-2"
              >
                <Icon name="code" size={20} /> GitHub
              </a>
            </li>
            <li className="pt-2 pb-1">
              <Link
                href="/download"
                onClick={() => setOpen(false)}
                className="flex h-11 items-center justify-center gap-2 rounded-xl bg-primary font-semibold text-bg hover:bg-primary-hover"
              >
                <Icon name="download" size={20} /> Tải ứng dụng
              </Link>
            </li>
          </ul>
        </nav>
      </div>
    </header>
  );
}
