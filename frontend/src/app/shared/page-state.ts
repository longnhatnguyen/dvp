import { ChangeDetectionStrategy, Component, Signal, computed, input } from '@angular/core';
import { Icon } from './icon';

/** Phần tối thiểu của 1 resource mà khung trang cần. */
export interface LoadState {
  isLoading: Signal<boolean>;
  error: Signal<unknown>;
  reload(): unknown;
}

/**
 * Khung trang xử lý đủ 3 trạng thái: đang tải lần đầu (khung xương giữ chỗ, không nhảy layout),
 * lỗi (thông báo + thử lại), có dữ liệu (đổi bộ lọc thì giữ dữ liệu cũ, làm mờ tới khi có dữ liệu mới).
 */
@Component({
  selector: 'app-page-state',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head">
      <h1>{{ title() }}</h1>
      @if (refreshing()) { <span class="page-head__busy" role="status">Đang cập nhật…</span> }
    </div>

    @if (error() && !hasData()) {
      <div class="card error-box" role="alert">
        <app-icon name="critical" [size]="22" />
        <div>
          <b>Không tải được dữ liệu</b>
          <p>Kiểm tra kết nối tới máy chủ báo cáo rồi thử lại.</p>
        </div>
        <button type="button" class="btn" (click)="resource().reload()"><app-icon name="refresh" [size]="16" />Thử lại</button>
      </div>
    } @else if (!hasData()) {
      <div class="skeleton" aria-busy="true" aria-label="Đang tải dữ liệu">
        <div class="kpi-grid">@for (i of placeholders; track i) { <div class="skeleton__tile"></div> }</div>
        <div class="report-grid"><div class="skeleton__card"></div><div class="skeleton__card"></div></div>
      </div>
    } @else {
      <div class="page-body" [class.stale]="refreshing()" [attr.aria-busy]="refreshing()">
        <ng-content />
      </div>
    }
  `,
})
export class PageState {
  readonly resource = input.required<LoadState>();
  readonly hasData = input.required<boolean>();
  readonly title = input('');

  protected readonly placeholders = [1, 2, 3, 4, 5, 6];
  protected readonly refreshing = computed(() => this.hasData() && this.resource().isLoading());
  protected readonly error = computed(() => this.resource().error());
}
