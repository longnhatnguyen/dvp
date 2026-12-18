import { ChangeDetectionStrategy, Component, computed, inject, output, signal } from '@angular/core';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/pager';
import { DEFAULT_PAGE_SIZE } from '../../shared/pager-rules';
import { AdminApi, formatVnDateTime, loadError } from '../admin/admin-api';
import { AdminDialog } from '../admin/admin-dialog';
import { LOGIN_RESULT_LABELS } from '../admin/admin.models';
import { RESULT_ICON, RESULT_TONE } from '../admin/login-history-view';
import { describeUserAgent } from '../admin/user-agent';

/**
 * "Lịch sử đăng nhập của tôi" (contract v1.16 mục 18.2): `GET /api/me/login-history`, 90 ngày gần nhất,
 * mới nhất trước. Mỗi lượt hai dòng (giờ và kết quả; trình duyệt và IP) để đọc được trên điện thoại.
 */
@Component({
  selector: 'app-my-login-history',
  imports: [AdminDialog, Icon, Pager],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-admin-dialog heading="Lịch sử đăng nhập của tôi" (closed)="closed.emit()">
      @if (!history.hasValue() && failure(); as f) {
        <div class="alert" role="alert">
          <app-icon name="critical" [size]="18" />
          <p>{{ f.message }}</p>
        </div>
      } @else if (!history.hasValue()) {
        <div aria-busy="true" aria-label="Đang tải lịch sử đăng nhập">
          @for (i of [1, 2, 3, 4, 5]; track i) { <div class="skel skel-block"></div> }
        </div>
      } @else if (!rows().length) {
        <p class="empty">Chưa có lượt đăng nhập nào trong 90 ngày qua.</p>
      } @else {
        @if (history.error()) {
          <div class="alert" role="alert"><app-icon name="critical" [size]="18" /><p>Không tải được trang này. Danh sách dưới đây là kết quả trước đó.</p></div>
        }
        <ul class="list" [attr.aria-busy]="history.isLoading()" [class.list--busy]="history.isLoading()">
          @for (r of rows(); track $index) {
            <li>
              <span class="when">{{ r.when }}</span>
              <span [class]="'act act--' + r.tone">
                @if (r.icon; as i) { <app-icon [name]="i" [size]="14" /> }
                {{ r.label }}
              </span>
              <span class="meta"><span [attr.title]="r.ua.title">{{ r.ua.label }}</span> · <span translate="no">{{ r.ip ?? '—' }}</span></span>
            </li>
          }
        </ul>
        @if (total() > pageSize()) {
          <app-pager label="Phân trang lịch sử đăng nhập" [total]="total()" [page]="page()" [pageSize]="pageSize()"
            (pageChange)="page.set($event)" (pageSizeChange)="pageSize.set($event); page.set(1)" />
        }
      }
      <div actions>
        @if (!history.hasValue() && failure()?.retry) {
          <button type="button" class="btn" (click)="history.reload()"><app-icon name="refresh" [size]="16" />Thử lại</button>
        }
      </div>
    </app-admin-dialog>
  `,
  styles: `
    .list { margin: 0; padding: 0; list-style: none; transition: opacity 0.15s; }
    .list--busy { opacity: 0.55; }
    .list li { display: grid; grid-template-columns: max-content 1fr; gap: 2px 12px; padding: 10px 0; border-bottom: 1px solid var(--border); }
    .list li:last-child { border-bottom: 0; }
    .when { color: var(--text-2); font-variant-numeric: tabular-nums; }
    .meta { grid-column: 1 / -1; font-size: 13px; color: var(--text-3); }
    .act { display: inline-flex; align-items: center; gap: 5px; }
    .act--warning { color: var(--warning-text); font-weight: 600; }
    .act--critical { color: var(--critical-text); font-weight: 600; }
    .empty { margin: 0; color: var(--text-2); }
    .skel { height: 44px; margin-top: 8px; }
    .alert { display: flex; gap: 10px; align-items: flex-start; padding: 10px 12px; border-radius: 8px; background: var(--critical-soft); color: var(--critical-text); font-size: 13px; margin-bottom: 8px; }
    .alert p { margin: 0; color: var(--text-1); }
    app-pager { margin-top: 8px; }
  `,
})
export class MyLoginHistory {
  readonly closed = output<void>();
  private readonly api = inject(AdminApi);

  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);
  protected readonly history = this.api.myLoginHistoryResource(() => ({ page: this.page(), pageSize: this.pageSize() }));
  protected readonly failure = computed(() => {
    const e = this.history.error();
    return e ? loadError(e) : null;
  });
  protected readonly total = computed(() => (this.history.hasValue() ? this.history.value().total : 0));
  protected readonly rows = computed(() =>
    (this.history.hasValue() ? this.history.value().items : []).map(it => ({
      when: formatVnDateTime(it.at),
      label: LOGIN_RESULT_LABELS[it.result] ?? it.result,
      tone: RESULT_TONE[it.result] ?? 'none',
      icon: RESULT_ICON[it.result] ?? null,
      ua: describeUserAgent(it.userAgent),
      ip: it.ip,
    })),
  );
}
