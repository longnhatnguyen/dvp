import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DashboardState } from '../core/dashboard-state';
import { formatDate } from '../core/format';
import { Icon } from '../shared/icon';

/**
 * "Dữ liệu mô phỏng" và "Số liệu đến": chỉ hiện ở màn số liệu. Tách thành component riêng để
 * /api/meta chỉ được gọi khi mở màn số liệu, không gọi ở trang quản trị.
 */
@Component({
  selector: 'app-shell-status',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'status' },
  template: `
    @if (meta(); as m) {
      @if (m.simulated) {
        <span class="chip--sim" title="Số liệu sinh tự động để minh hoạ giao diện, không phải số liệu thật của cảng">
          <app-icon name="info" [size]="14" />Dữ liệu mô phỏng
        </span>
      }
      <span class="asof">Số liệu đến {{ asOf(m.dataEnd) }}</span>
    }
  `,
  styles: `
    :host { display: flex; align-items: center; gap: 12px; min-width: 0; }
    .asof { font-size: 13px; color: var(--text-2); white-space: nowrap; }
    .chip--sim {
      display: inline-flex; align-items: center; gap: 6px; padding: 4px 10px; border-radius: 999px;
      background: var(--warning-soft); color: var(--warning-text); font-size: 13px; font-weight: 600; white-space: nowrap;
    }
    @media (max-width: 900px) { .asof { display: none; } }
  `,
})
export class ShellStatus {
  private readonly state = inject(DashboardState);
  protected readonly meta = computed(() => (this.state.meta.hasValue() ? this.state.meta.value() : undefined));
  protected readonly asOf = formatDate;
}
