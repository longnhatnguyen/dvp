import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DashboardState, PeriodOption } from '../core/dashboard-state';
import { CompareMode, PeriodType } from '../core/models';
import { Icon } from '../shared/icon';

/** Một hàng bộ lọc duy nhất, áp cho mọi biểu đồ trên trang. */
@Component({
  selector: 'app-filter-bar',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="filters" role="group" aria-label="Bộ lọc báo cáo">
      <div class="seg" role="group" aria-label="Loại kỳ">
        @for (t of types; track t.id) {
          <button type="button" [class.active]="state.periodType() === t.id" [attr.aria-pressed]="state.periodType() === t.id"
            (click)="state.setPeriodType(t.id)">{{ t.label }}</button>
        }
      </div>

      <div class="period">
        <button type="button" class="icon-btn period__step" [disabled]="!older()" (click)="go(older())"
          [attr.aria-label]="older() ? 'Kỳ trước: ' + older()!.label : 'Không có kỳ trước'" [attr.title]="older()?.label ?? null">
          <app-icon name="chevronLeft" />
        </button>
        <label class="select">
          <span class="sr-only">Kỳ báo cáo</span>
          <select [value]="state.selected()?.value ?? ''" (change)="state.setPeriod($any($event.target).value)"
            [disabled]="state.options().length === 0">
            @for (g of groups(); track g.year) {
              @if (g.year) {
                <optgroup [label]="g.year">
                  @for (o of g.options; track o.value) {
                    <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ o.label }}</option>
                  }
                </optgroup>
              } @else {
                @for (o of g.options; track o.value) {
                  <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ o.label }}</option>
                }
              }
            }
          </select>
        </label>
        <button type="button" class="icon-btn period__step" [disabled]="!newer()" (click)="go(newer())"
          [attr.aria-label]="newer() ? 'Kỳ sau: ' + newer()!.label : 'Không có kỳ sau'" [attr.title]="newer()?.label ?? null">
          <app-icon name="chevron" />
        </button>
      </div>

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
    .period { display: flex; align-items: center; gap: 2px; }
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

  /** Vị trí kỳ đang chọn trong options() (mới nhất trước). */
  private readonly index = computed(() => {
    const value = this.state.selected()?.value;
    return this.state.options().findIndex(o => o.value === value);
  });

  /** Kỳ liền trước (cũ hơn) và liền sau (mới hơn); null ở hai đầu danh sách. */
  protected readonly older = computed<PeriodOption | null>(() => {
    const i = this.index();
    return i < 0 ? null : (this.state.options()[i + 1] ?? null);
  });
  protected readonly newer = computed<PeriodOption | null>(() => {
    const i = this.index();
    return i <= 0 ? null : (this.state.options()[i - 1] ?? null);
  });

  /** Danh sách kỳ nhóm theo năm (tháng, quý); kiểu năm thì không cần nhóm. */
  protected readonly groups = computed(() => {
    const options = this.state.options();
    if (this.state.periodType() === 'year') return [{ year: '', options }];
    const groups: { year: string; options: PeriodOption[] }[] = [];
    for (const o of options) {
      const last = groups[groups.length - 1];
      if (last?.year === String(o.year)) last.options.push(o);
      else groups.push({ year: String(o.year), options: [o] });
    }
    return groups;
  });

  protected go(option: PeriodOption | null): void {
    if (option) this.state.setPeriod(option.value);
  }
}
