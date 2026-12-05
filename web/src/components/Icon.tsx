import type { CSSProperties } from "react";

type IconProps = {
  /** Tên icon trong Google Material Symbols, vd: "monitoring" */
  name: string;
  /** Kích thước (px). Đặt bằng inline style vì stylesheet của Google cố định 24px. */
  size?: number;
  filled?: boolean;
  className?: string;
  /** Nếu có, icon được đọc bởi trình đọc màn hình; nếu không, icon chỉ để trang trí. */
  label?: string;
};

export function Icon({ name, size = 24, filled = false, className = "", label }: IconProps) {
  const style: CSSProperties = { fontSize: size };
  if (filled) {
    style.fontVariationSettings = `"FILL" 1, "wght" 400, "GRAD" 0, "opsz" ${Math.min(48, Math.max(20, size))}`;
  }
  return (
    <span
      className={`material-symbols-rounded ${className}`}
      style={style}
      aria-hidden={label ? undefined : true}
      role={label ? "img" : undefined}
      aria-label={label}
    >
      {name}
    </span>
  );
}
