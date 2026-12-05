import Link from "next/link";
import { ISSUES_URL, RELEASES_URL, REPO_URL, SITE } from "@/content/site";
import { Disclaimer } from "./Disclaimer";
import { Icon } from "./Icon";
import { LogoMark } from "./Logo";

const linkCls = "text-sm text-muted transition-colors hover:text-fg";

export function Footer() {
  const year = new Date().getFullYear();
  return (
    <footer className="mt-16 border-t border-line/70 bg-surface/30">
      <div className="mx-auto w-full max-w-6xl px-5 py-12 sm:px-6 lg:px-8">
        <div className="grid gap-10 md:grid-cols-[1.4fr_1fr_1fr]">
          <div>
            <Link href="/" className="inline-flex items-center gap-2.5 font-semibold text-fg">
              <LogoMark size={28} />
              {SITE.name}
            </Link>
            <p className="mt-3 max-w-sm text-sm leading-relaxed text-muted">{SITE.shortDescription}</p>
          </div>

          <nav aria-label="Sản phẩm">
            <h2 className="text-sm font-semibold text-fg">Sản phẩm</h2>
            <ul className="mt-3 space-y-2.5">
              <li><Link className={linkCls} href="/#tinh-nang">Tính năng</Link></li>
              <li><Link className={linkCls} href="/#bao-cao">Nội dung báo cáo</Link></li>
              <li><Link className={linkCls} href="/#faq">Hỏi đáp</Link></li>
              <li><Link className={linkCls} href="/download">Tải ứng dụng</Link></li>
            </ul>
          </nav>

          <nav aria-label="Mã nguồn">
            <h2 className="text-sm font-semibold text-fg">Mã nguồn</h2>
            <ul className="mt-3 space-y-2.5">
              <li>
                <a className={`${linkCls} inline-flex items-center gap-1.5`} href={REPO_URL} target="_blank" rel="noopener noreferrer">
                  <Icon name="code" size={18} /> GitHub
                </a>
              </li>
              <li>
                <a className={`${linkCls} inline-flex items-center gap-1.5`} href={RELEASES_URL} target="_blank" rel="noopener noreferrer">
                  <Icon name="new_releases" size={18} /> Bản phát hành
                </a>
              </li>
              <li>
                <a className={`${linkCls} inline-flex items-center gap-1.5`} href={ISSUES_URL} target="_blank" rel="noopener noreferrer">
                  <Icon name="bug_report" size={18} /> Báo lỗi
                </a>
              </li>
            </ul>
          </nav>
        </div>

        <Disclaimer className="mt-10" />

        <div className="mt-8 flex flex-col gap-2 text-xs text-muted sm:flex-row sm:items-center sm:justify-between">
          <p>© {year} {SITE.name}</p>
          <p>Tên các nguồn dữ liệu và mô hình AI được nhắc đến thuộc về chủ sở hữu tương ứng.</p>
        </div>
      </div>
    </footer>
  );
}
