"use client";

import { useId, useRef, useState, type KeyboardEvent } from "react";
import { FAQ_ITEMS } from "@/content/faq";
import { Icon } from "./Icon";
import { Container, SectionHeading } from "./ui";

export function Faq() {
  const [openIndex, setOpenIndex] = useState<number | null>(0);
  const baseId = useId();
  const buttonsRef = useRef<(HTMLButtonElement | null)[]>([]);

  // Điều hướng bằng phím mũi tên / Home / End giữa các câu hỏi
  const onKeyDown = (e: KeyboardEvent<HTMLButtonElement>, index: number) => {
    const last = FAQ_ITEMS.length - 1;
    let next: number | null = null;
    if (e.key === "ArrowDown") next = index === last ? 0 : index + 1;
    else if (e.key === "ArrowUp") next = index === 0 ? last : index - 1;
    else if (e.key === "Home") next = 0;
    else if (e.key === "End") next = last;
    if (next !== null) {
      e.preventDefault();
      buttonsRef.current[next]?.focus();
    }
  };

  return (
    <section id="faq" aria-labelledby="faq-title" className="py-20 sm:py-24">
      <Container className="max-w-3xl">
        <SectionHeading id="faq-title" eyebrow="Hỏi đáp" title="Câu hỏi thường gặp" />
        <div className="mt-12 divide-y divide-line rounded-2xl border border-line bg-surface/60">
          {FAQ_ITEMS.map((item, i) => {
            const open = openIndex === i;
            const btnId = `${baseId}-q-${i}`;
            const panelId = `${baseId}-a-${i}`;
            return (
              <div key={item.question}>
                <h3>
                  <button
                    ref={(el) => {
                      buttonsRef.current[i] = el;
                    }}
                    id={btnId}
                    type="button"
                    aria-expanded={open}
                    aria-controls={panelId}
                    onClick={() => setOpenIndex(open ? null : i)}
                    onKeyDown={(e) => onKeyDown(e, i)}
                    className="flex w-full items-center justify-between gap-4 px-5 py-5 text-left text-[15px] font-semibold text-fg transition-colors hover:text-primary sm:px-6 sm:text-base"
                  >
                    <span>{item.question}</span>
                    <Icon
                      name="expand_more"
                      className={`text-muted transition-transform duration-200 ${open ? "rotate-180" : ""}`}
                    />
                  </button>
                </h3>
                <div
                  id={panelId}
                  role="region"
                  aria-labelledby={btnId}
                  hidden={!open}
                  className="px-5 pb-5 sm:px-6"
                >
                  <div className="space-y-3 text-[15px] leading-relaxed text-muted">
                    {item.answer.map((p) => (
                      <p key={p}>{p}</p>
                    ))}
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      </Container>
    </section>
  );
}
