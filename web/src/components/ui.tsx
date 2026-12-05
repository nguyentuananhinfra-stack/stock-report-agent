import Link from "next/link";
import type { ReactNode } from "react";
import { Icon } from "./Icon";

export function Container({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <div className={`mx-auto w-full max-w-6xl px-5 sm:px-6 lg:px-8 ${className}`}>{children}</div>;
}

type SectionHeadingProps = {
  eyebrow?: string;
  title: ReactNode;
  description?: ReactNode;
  id?: string;
  align?: "center" | "left";
};

export function SectionHeading({ eyebrow, title, description, id, align = "center" }: SectionHeadingProps) {
  const alignCls = align === "center" ? "mx-auto text-center" : "";
  return (
    <div className={`max-w-2xl ${alignCls}`}>
      {eyebrow && (
        <p className="text-sm font-semibold tracking-wide text-primary uppercase">{eyebrow}</p>
      )}
      <h2 id={id} className="mt-3 text-3xl font-semibold tracking-tight text-balance text-fg sm:text-4xl">
        {title}
      </h2>
      {description && <p className="mt-4 text-base leading-relaxed text-pretty text-muted sm:text-lg">{description}</p>}
    </div>
  );
}

type ButtonLinkProps = {
  href: string;
  children: ReactNode;
  icon?: string;
  variant?: "primary" | "secondary" | "ghost";
  size?: "md" | "lg";
  external?: boolean;
  className?: string;
  ariaLabel?: string;
};

const VARIANTS = {
  primary:
    "bg-primary text-bg shadow-[0_8px_30px_-8px_rgb(91_140_255/0.65)] hover:bg-primary-hover",
  secondary: "border border-line bg-surface/80 text-fg hover:border-primary/60 hover:bg-surface-2",
  ghost: "text-fg hover:bg-surface-2",
} as const;

const SIZES = {
  md: "h-10 px-4 text-sm gap-2",
  lg: "h-12 px-6 text-base gap-2.5",
} as const;

export function ButtonLink({
  href,
  children,
  icon,
  variant = "primary",
  size = "md",
  external = false,
  className = "",
  ariaLabel,
}: ButtonLinkProps) {
  const cls = `inline-flex items-center justify-center rounded-xl font-semibold whitespace-nowrap transition-colors duration-200 ${VARIANTS[variant]} ${SIZES[size]} ${className}`;
  const content = (
    <>
      {icon && <Icon name={icon} size={size === "lg" ? 22 : 20} />}
      <span>{children}</span>
    </>
  );
  if (external) {
    return (
      <a href={href} className={cls} aria-label={ariaLabel} target="_blank" rel="noopener noreferrer">
        {content}
      </a>
    );
  }
  return (
    <Link href={href} className={cls} aria-label={ariaLabel}>
      {content}
    </Link>
  );
}

export function IconTile({ name, tone = "primary" }: { name: string; tone?: "primary" | "accent" | "up" }) {
  const tones = {
    primary: "bg-primary/12 text-primary ring-primary/25",
    accent: "bg-accent/12 text-accent ring-accent/25",
    up: "bg-up/12 text-up ring-up/25",
  } as const;
  return (
    <span className={`inline-flex size-11 items-center justify-center rounded-xl ring-1 ring-inset ${tones[tone]}`}>
      <Icon name={name} size={24} />
    </span>
  );
}
