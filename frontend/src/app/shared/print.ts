import { DOCUMENT, Injectable, Injector, afterNextRender, inject, signal } from '@angular/core';
import { vnDateTime } from '../core/data-source';
import { ThemeService } from '../core/theme';

/** Lớp trên `<html>` trong lúc đo bố cục in (xem `Echart`): bật cùng luật CSS như `@media print`. */
export const PRINT_MEASURE_CLASS = 'print-measure';

/**
 * In / PDF bằng hộp in của trình duyệt (contract v1.15 mục 17.4), không có endpoint, không cài gói.
 * - In cả màn: `window.print()`; CSS `@media print` ẩn menu, thanh lọc, nút và thêm dòng đầu trang in.
 * - In một thẻ: đánh dấu thẻ (`cardId`), thêm lớp `print-one` lên `<body>` để CSS chỉ giữ đầu trang và thẻ đó; thẻ
 *   hiện thêm bảng số đầy đủ. Chờ một lượt render rồi mới mở hộp in.
 * - Giao diện tối: đổi tạm sang sáng trước khi in (giấy trắng), trả lại sau khi đóng hộp in. Ctrl+P thì không kịp đổi.
 * Thời điểm in ghi vào các phần tử `.print-time` ngay lúc `beforeprint`, đúng cả khi in bằng Ctrl+P.
 */
@Injectable({ providedIn: 'root' })
export class PrintService {
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);
  private readonly theme = inject(ThemeService);

  /** Thẻ đang được in riêng; null khi in cả màn hoặc không in. */
  readonly cardId = signal<string | null>(null);
  private restoreDark = false;

  constructor() {
    const win = this.document.defaultView;
    win?.addEventListener('beforeprint', () => this.stamp());
    win?.addEventListener('afterprint', () => this.cleanup());
  }

  printPage(): void {
    this.run();
  }

  printCard(id: string): void {
    this.cardId.set(id);
    this.document.body.classList.add('print-one');
    this.run();
  }

  private run(): void {
    if (this.theme.mode() === 'dark') {
      this.restoreDark = true;
      this.theme.mode.set('light');
    } else if (!this.cardId()) {
      this.document.defaultView?.print();
      return;
    }
    // Đợi biểu đồ đổi màu và thẻ hiện bảng số rồi mới mở hộp in.
    afterNextRender(() => this.document.defaultView?.print(), { injector: this.injector });
  }

  private stamp(): void {
    const now = vnDateTime(new Date().toISOString());
    this.document.querySelectorAll<HTMLElement>('.print-time').forEach(el => (el.textContent = now));
  }

  private cleanup(): void {
    this.document.body.classList.remove('print-one');
    if (this.cardId()) this.cardId.set(null);
    if (this.restoreDark) {
      this.restoreDark = false;
      this.theme.mode.set('dark');
    }
  }
}
