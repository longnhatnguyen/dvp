import { DOCUMENT, Injectable, Injector, afterNextRender, inject, signal } from '@angular/core';
import { vnDateTime } from '../core/data-source';
import { ThemeService } from '../core/theme';

/** Lớp trên `<html>` trong lúc đo bố cục in (xem `Echart`): bật cùng luật CSS như `@media print`. */
export const PRINT_MEASURE_CLASS = 'print-measure';
/** Sự kiện trên `window` khi đã dọn xong một lần in (kể cả khi trình duyệt không bắn `afterprint`): biểu đồ trả lại cỡ cũ. */
export const PRINT_DONE_EVENT = 'dvp-print-done';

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

  /** Đang có lớp tạm của một lần in (in thẻ, đổi giao diện) chờ dọn. */
  private pending = false;

  constructor() {
    const win = this.document.defaultView;
    win?.addEventListener('beforeprint', () => this.stamp());
    win?.addEventListener('afterprint', () => this.cleanup());
    // Dự phòng khi trình duyệt không bắn `afterprint`: hết chế độ in, hoặc người dùng thao tác lại trên trang
    // (hộp in là modal, còn mở thì không bấm được vào trang).
    win?.matchMedia?.('print').addEventListener('change', e => { if (!e.matches) this.cleanup(); });
    const onUse = () => { if (this.pending) this.cleanup(); };
    this.document.addEventListener('pointerdown', onUse, true);
    this.document.addEventListener('keydown', onUse, true);
  }

  printPage(): void {
    this.cleanup(); // bỏ dấu của lần in thẻ trước nếu chưa được dọn
    this.run();
  }

  printCard(id: string): void {
    this.cleanup();
    this.cardId.set(id);
    this.document.body.classList.add('print-one');
    this.run();
  }

  private run(): void {
    this.pending = true;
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
    const had = this.pending;
    this.pending = false;
    if (had) this.document.defaultView?.dispatchEvent(new Event(PRINT_DONE_EVENT));
    this.document.body.classList.remove('print-one');
    if (this.cardId()) this.cardId.set(null);
    if (this.restoreDark) {
      this.restoreDark = false;
      this.theme.mode.set('dark');
    }
  }
}
