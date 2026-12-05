import { DISCLAIMER } from "@/content/site";
import { Icon } from "./Icon";

export function Disclaimer({ className = "" }: { className?: string }) {
  return (
    <div
      className={`flex gap-3 rounded-2xl border border-line bg-surface/70 p-4 text-sm leading-relaxed text-muted ${className}`}
    >
      <Icon name="info" size={20} className="mt-0.5 text-primary" />
      <p>
        <strong className="font-semibold text-fg">Lưu ý: </strong>
        {DISCLAIMER}
      </p>
    </div>
  );
}
