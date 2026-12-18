import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from './icon';

/**
 * Phần chưa có yêu cầu hoặc chưa có nguồn dữ liệu: trạng thái trống lịch sự, không phải lỗi.
 * - `page`: cả trang (tiêu đề h1 + khối giữa trang);
 * - `inline`: một dòng gọn trong khung khác (vd "Đồng bộ tự động: Đang phát triển").
 */
@Component({
  selector: 'app-coming-soon',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (variant() === 'inline') {
      <p class="cs-inline">
        <span class="cs-inline__label">{{ heading() }}:</span>
        <span class="cs-tag">Đang phát triển</span>
        @if (text()) { <span class="cs-inline__text">{{ text() }}</span> }
      </p>
    } @else {
      <div class="page-head"><h1>{{ heading() }}</h1></div>
      <section class="card cs" role="status" [attr.aria-label]="heading() + ': đang phát triển'">
        <span class="cs__icon"><app-icon class="cs__gear" name="gear" [size]="26" /></span>
        <span class="cs-tag">Đang phát triển</span>
        <h2 class="cs__title">{{ title() || heading() + ' đang được xây dựng' }}</h2>
        @if (text()) { <p class="cs__text">{{ text() }}</p> }
        <ng-content />
      </section>
    }
  `,
  styles: `
    :host { display: block; }
    .cs { display: grid; justify-items: center; gap: 10px; padding: 48px 24px; text-align: center; }
    .cs__icon { display: grid; place-items: center; width: 56px; height: 56px; border-radius: 50%; background: var(--surface-2); color: var(--text-2); }
    /* Bánh răng quay chậm: báo "đang làm" mà không gây rối mắt. Người tắt chuyển động thì đứng yên. */
    .cs__gear { animation: cs-spin 6s linear infinite; }
    @keyframes cs-spin { to { transform: rotate(360deg); } }
    @media (prefers-reduced-motion: reduce) { .cs__gear { animation: none; } }
    .cs__title { margin: 4px 0 0; font-size: 17px; font-weight: 650; color: var(--text-1); }
    .cs__text { margin: 0; max-width: 60ch; font-size: 14px; line-height: 1.6; color: var(--text-2); }
    .cs-tag {
      display: inline-flex; align-items: center; height: 22px; padding: 0 9px; border-radius: 999px;
      border: 1px solid var(--border-strong); background: var(--surface-2); color: var(--text-2);
      font-size: 12px; font-weight: 600; white-space: nowrap;
    }
    .cs-inline { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; margin: 0; font-size: 13px; color: var(--text-2); }
    .cs-inline__label { font-weight: 600; color: var(--text-1); }
    .cs-inline__text { color: var(--text-3); }
  `,
})
export class ComingSoon {
  /** Tên phần: tiêu đề trang (page) hoặc nhãn trước thẻ (inline). */
  readonly heading = input.required<string>();
  readonly title = input('');
  /** Một câu giải thích vì sao chưa có. */
  readonly text = input('');
  readonly variant = input<'page' | 'inline'>('page');
}
