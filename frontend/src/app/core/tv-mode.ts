import { DOCUMENT, Injectable, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';

/**
 * Chế độ TV của màn Điều hành (contract v1.19 mục 20.6): ẩn menu và khung, toàn màn hình, chữ lớn hơn. `Esc` để thoát.
 * Trạng thái toàn cục (không phải route riêng) để giữ nguyên màn và kỳ đang xem khi bật/tắt; khung (Shell) đọc `on`.
 * Trình duyệt tự thoát toàn màn hình khi bấm `Esc`; nghe `fullscreenchange` để tắt luôn chế độ TV.
 */
@Injectable({ providedIn: 'root' })
export class TvMode {
  private readonly document = inject(DOCUMENT);
  private readonly state = signal(false);
  readonly on = this.state.asReadonly();

  constructor() {
    // Rời màn Điều hành (đổi giữa Hiện tại, Định kỳ, hai module thì vẫn giữ) thì thoát, để màn khác có lại menu.
    inject(Router).events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd)).subscribe(e => {
      if (!e.urlAfterRedirects.startsWith('/dieu-hanh/')) this.exit();
    });
    this.document.addEventListener('fullscreenchange', () => {
      if (!this.document.fullscreenElement && this.state()) this.exit();
    });
    // Esc thoát kể cả khi trình duyệt chặn toàn màn hình (iframe, quyền) hoặc không tự thoát; Esc đang đóng hộp phóng to thì thôi.
    this.document.addEventListener('keydown', e => {
      if (e.key === 'Escape' && this.state() && !this.document.querySelector('dialog[open]')) this.exit();
    });
  }

  /**
   * Bố cục chuẩn rộng 1440 px. Zoom = min(rộng / 1440, mức để cả màn vừa chiều cao), tối đa 2,5: màn to phóng lên,
   * màn thấp hoặc nhiều khối thì co lại, không cuộn dọc hay ngang. Tính lại khi đổi cỡ cửa sổ và khi khối nội dung
   * đổi cỡ (dữ liệu tải xong).
   */
  private static readonly BASE_WIDTH = 1440;
  private static readonly MAX_ZOOM = 2.5;
  private static readonly MIN_ZOOM = 0.5;
  private readonly onResize = () => this.applyZoom();
  private observer: MutationObserver | null = null;
  private sizer: ResizeObserver | null = null;
  private frame = 0;

  private zoomOf(): number {
    return Number(this.document.documentElement.style.getPropertyValue('--tv-zoom')) || 1;
  }

  private setZoom(z: number): void {
    this.document.documentElement.style.setProperty('--tv-zoom', z.toFixed(3));
  }

  /** Đo thật (ép layout) rồi chỉnh: vài vòng chia tỷ lệ theo chiều cao, cuối cùng nhích xuống tới khi hết tràn. */
  private applyZoom(): void {
    const win = this.document.defaultView;
    if (!win || !this.state()) return;
    const root = this.document.documentElement;
    const before = this.zoomOf();
    const byWidth = Math.min(TvMode.MAX_ZOOM, Math.max(TvMode.MIN_ZOOM, win.innerWidth / TvMode.BASE_WIDTH));
    const overflow = () => root.scrollHeight > win.innerHeight || root.scrollWidth > win.innerWidth;
    // Chia đôi giữa mức sàn và mức theo chiều rộng: chiều cao không tỷ lệ thuận với zoom (đổi zoom thì bố cục co giãn lại).
    let z = byWidth;
    this.setZoom(z);
    if (overflow()) {
      let lo = TvMode.MIN_ZOOM, hi = byWidth;
      for (let i = 0; i < 9; i++) {
        const mid = (lo + hi) / 2;
        this.setZoom(mid);
        if (overflow()) hi = mid;
        else lo = mid;
      }
      z = lo;
      this.setZoom(z);
    }
    // Biểu đồ ECharts đo lại khung theo sự kiện resize; chỉ phát khi zoom đổi (sự kiện đó gọi lại hàm này).
    if (Math.abs(this.zoomOf() - before) >= 0.005) win.requestAnimationFrame(() => win.dispatchEvent(new Event('resize')));
  }

  /** Gom các lần khối nội dung đổi cỡ trong cùng một khung hình. */
  private schedule(): void {
    const win = this.document.defaultView;
    if (!win || this.frame) return;
    this.frame = win.requestAnimationFrame(() => {
      this.frame = 0;
      this.applyZoom();
    });
  }

  enter(): void {
    if (this.state()) return;
    this.state.set(true);
    this.document.documentElement.classList.add('tv');
    this.setZoom(TvMode.MAX_ZOOM);
    this.applyZoom();
    this.document.defaultView?.addEventListener('resize', this.onResize);
    const content = this.document.querySelector('.content');
    // Dữ liệu tải xong, đổi màn hay đổi kỳ đều đổi DOM trong khung nội dung: đo lại.
    if (content && typeof MutationObserver !== 'undefined') {
      this.observer = new MutationObserver(() => this.schedule());
      this.observer.observe(content, { childList: true, subtree: true, characterData: true });
    }
    if (content && typeof ResizeObserver !== 'undefined') {
      this.sizer = new ResizeObserver(() => this.schedule());
      this.sizer.observe(content);
    }
    const root = this.document.documentElement;
    if (root.requestFullscreen && !this.document.fullscreenElement) root.requestFullscreen().catch(() => undefined);
  }

  exit(): void {
    if (!this.state()) return;
    this.state.set(false);
    this.document.documentElement.classList.remove('tv');
    this.document.defaultView?.removeEventListener('resize', this.onResize);
    this.observer?.disconnect();
    this.observer = null;
    this.sizer?.disconnect();
    this.sizer = null;
    this.document.documentElement.style.removeProperty('--tv-zoom');
    if (this.document.fullscreenElement) this.document.exitFullscreen().catch(() => undefined);
  }

  toggle(): void {
    if (this.state()) this.exit();
    else this.enter();
  }
}
