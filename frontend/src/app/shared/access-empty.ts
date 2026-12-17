import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from './icon';

/**
 * Màn xem được nhưng vai trò không có chỉ tiêu hay báo cáo nào ở đây (contract v1.9 mục 8: `kpis = []`, `reports = []`).
 * Khác "chưa có số liệu của kỳ": đổi kỳ cũng vậy, nên không gợi ý chọn kỳ khác.
 */
@Component({
  selector: 'app-access-empty',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card access-empty" role="status">
      <app-icon name="lock" [size]="20" />
      <div>
        <b>Chưa có báo cáo nào được cấp cho bạn ở màn {{ screen() }}</b>
        <p>{{ hint() || 'Vai trò của bạn chưa có quyền xem chỉ tiêu hay báo cáo nào ở đây. Liên hệ quản trị hệ thống nếu cần.' }}</p>
      </div>
    </section>
  `,
  styles: `
    .access-empty { display: flex; gap: 12px; align-items: flex-start; padding: 32px 20px; color: var(--text-3); }
    b { color: var(--text-1); font-weight: 600; }
    p { margin: 2px 0 0; font-size: 14px; color: var(--text-2); }
  `,
})
export class AccessEmpty {
  readonly screen = input.required<string>();
  readonly hint = input<string | null>(null);
}
