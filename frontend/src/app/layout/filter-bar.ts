import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DashboardState } from '../core/dashboard-state';
import { CompareMode, PeriodType } from '../core/models';

/** Một hàng bộ lọc duy nhất, áp cho mọi biểu đồ trên trang. */
@Component({
  selector: 'app-filter-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="filters" role="group" aria-label="Bộ lọc báo cáo">
      <div class="seg" role="group" aria-label="Loại kỳ">
        @for (t of types; track t.id) {
          <button type="button" [class.active]="state.periodType() === t.id" [attr.aria-pressed]="state.periodType() === t.id"
            (click)="state.setPeriodType(t.id)">{{ t.label }}</button>
        }
      </div>

      <label class="select">
        <span class="sr-only">Kỳ báo cáo</span>
        <select [value]="state.selected()?.value ?? ''" (change)="state.setPeriod($any($event.target).value)"
          [disabled]="state.options().length === 0">
          @for (o of state.options(); track o.value) {
            <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ o.label }}</option>
          }
        </select>
      </label>

      <div class="filters__compare">
        <span class="filters__label">So với</span>
        <div class="seg" role="group" aria-label="So sánh với">
          @for (c of compares; track c.id) {
            <button type="button" [class.active]="state.compare() === c.id" [attr.aria-pressed]="state.compare() === c.id"
              (click)="state.setCompare(c.id)">{{ c.label }}</button>
          }
        </div>
      </div>
    </div>
  `,
  styles: `
    .filters { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
    .filters__compare { display: flex; align-items: center; gap: 8px; }
    .filters__label { font-size: 13px; color: var(--text-2); }
  `,
})
export class FilterBar {
  protected readonly state = inject(DashboardState);

  protected readonly types: { id: PeriodType; label: string }[] = [
    { id: 'month', label: 'Tháng' },
    { id: 'quarter', label: 'Quý' },
    { id: 'year', label: 'Năm' },
  ];

  protected readonly compares: { id: CompareMode; label: string }[] = [
    { id: 'plan', label: 'Kế hoạch' },
    { id: 'yoy', label: 'Cùng kỳ' },
  ];
}
