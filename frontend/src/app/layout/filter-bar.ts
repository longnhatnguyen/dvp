import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { DashboardState } from '../core/dashboard-state';
import { CompareMode, PeriodType } from '../core/models';
import { DEV_PERIODS, PERIOD_LABEL } from '../core/period-rules';
import { PeriodPicker } from './period-picker';

const COMPARE_LABEL: Record<CompareMode, string> = { prev: 'Kỳ trước', yoy: 'Cùng kỳ' };
const COMPARE_TITLE: Record<CompareMode, string> = { prev: 'So với kỳ liền trước', yoy: 'So với cùng kỳ năm trước' };

/**
 * Một hàng bộ lọc, áp cho mọi biểu đồ trên trang (contract v1.8 mục 15): kiểu kỳ (ô chọn, vì 9 kiểu + 2 kiểu đang
 * phát triển không vừa một nhóm nút), ô giá trị của kỳ, công tắc so sánh. Trạng thái nằm trên URL.
 */
@Component({
  selector: 'app-filter-bar',
  imports: [PeriodPicker],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="filters" role="group" aria-label="Bộ lọc báo cáo">
      <label class="select" [class.select--compact]="compact()">
        <span class="sr-only">Kiểu kỳ</span>
        <select (change)="setType($any($event.target).value)">
          @for (t of state.periodTypes(); track t) {
            <option [value]="t" [selected]="state.periodType() === t">{{ label[t] }}</option>
          }
          @for (t of dev; track t.id) { <option [value]="t.id" disabled>{{ t.label }} (đang phát triển)</option> }
        </select>
      </label>

      <app-period-picker class="filters__period" [compact]="compact()" />

      <div class="seg filters__cmp" role="group" aria-label="So sánh với">
        @for (m of state.compareModes(); track m) {
          <button type="button" [class.active]="state.compare() === m" [attr.aria-pressed]="state.compare() === m"
            [title]="compareTitle[m]" (click)="state.setCompare(m)">{{ compareLabel[m] }}</button>
        }
        <button type="button" class="filters__soon" aria-disabled="true" title="So kế hoạch: Đang phát triển">Kế hoạch<span class="sr-only">: đang phát triển</span></button>
      </div>

    </div>
  `,
  styles: `
    .filters { display: flex; align-items: center; gap: 8px 12px; flex-wrap: wrap; }
    .filters__soon { opacity: 0.55; cursor: not-allowed; }
    @media (pointer: coarse) { .filters__cmp button { min-height: 38px; } }
    /* Điện thoại: hàng 1 kiểu kỳ + công tắc so sánh, hàng 2 ô kỳ chiếm trọn chiều ngang (đủ chỗ cho 2 ô ngày). */
    @media (max-width: 600px) {
      .filters { gap: 6px 8px; justify-content: space-between; }
      .filters__period { order: 2; flex: 1 1 100%; min-width: 0; }
      .seg button { padding: 0 10px; }
      .filters__soon { display: none; }
    }
  `,
})
export class FilterBar {
  protected readonly state = inject(DashboardState);
  protected readonly label = PERIOD_LABEL;
  protected readonly dev = DEV_PERIODS;
  protected readonly compareLabel = COMPARE_LABEL;
  protected readonly compareTitle = COMPARE_TITLE;

  /** Màn hẹp (điện thoại): điều khiển gọn để bộ lọc vừa hai dòng. */
  protected readonly compact = signal(false);

  constructor() {
    const destroy = inject(DestroyRef);
    const query = matchMedia('(max-width: 600px)');
    const update = () => this.compact.set(query.matches);
    update();
    query.addEventListener('change', update);
    destroy.onDestroy(() => query.removeEventListener('change', update));
  }

  protected setType(type: string): void {
    if (this.state.periodTypes().includes(type as PeriodType)) this.state.setPeriodType(type as PeriodType);
  }
}
