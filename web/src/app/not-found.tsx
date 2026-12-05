import type { Metadata } from "next";
import { Icon } from "@/components/Icon";
import { ButtonLink, Container } from "@/components/ui";

export const metadata: Metadata = {
  title: "Không tìm thấy trang",
};

export default function NotFound() {
  return (
    <Container className="flex flex-col items-center py-24 text-center sm:py-32">
      <span className="flex size-16 items-center justify-center rounded-2xl bg-primary/12 text-primary ring-1 ring-primary/25 ring-inset">
        <Icon name="travel_explore" size={32} />
      </span>
      <p className="mt-8 text-sm font-semibold tracking-wide text-primary">Lỗi 404</p>
      <h1 className="mt-2 text-3xl font-semibold tracking-tight text-fg sm:text-4xl">Không tìm thấy trang</h1>
      <p className="mt-4 max-w-md text-base text-muted">
        Trang bạn tìm có thể đã được đổi địa chỉ hoặc không tồn tại.
      </p>
      <div className="mt-8 flex flex-col gap-3 sm:flex-row">
        <ButtonLink href="/" icon="home">
          Về trang chủ
        </ButtonLink>
        <ButtonLink href="/download" icon="download" variant="secondary">
          Tải ứng dụng
        </ButtonLink>
      </div>
    </Container>
  );
}
