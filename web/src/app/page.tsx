import { Architecture } from "@/components/Architecture";
import { Faq } from "@/components/Faq";
import { Features } from "@/components/Features";
import { FinalCta } from "@/components/FinalCta";
import { Hero } from "@/components/Hero";
import { ReportSections } from "@/components/ReportSections";
import { Trust } from "@/components/Trust";

export default function HomePage() {
  return (
    <>
      <Hero />
      <Features />
      <Architecture />
      <ReportSections />
      <Trust />
      <Faq />
      <FinalCta />
    </>
  );
}
