import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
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
      <!-- Điện thoại: loại kỳ thành ô chọn để cả bộ lọc nằm gọn trong một dòng. -->
      @if (compact()) {
        <label class="select select--compact">
          <span class="sr-only">Loại kỳ</span>
          <select [value]="state.periodType()" (change)="state.setPeriodType($any($event.target).value)">
            @for (t of types; track t.id) { <option [value]="t.id" [selected]="state.periodType() === t.id">{{ t.label }}</option> }
          </select>
        </label>
      } @else {
        <div class="seg" role="group" aria-label="Loại kỳ">
          @for (t of types; track t.id) {
            <button type="button" [class.active]="state.periodType() === t.id" [attr.aria-pressed]="state.periodType() === t.id"
              (click)="state.setPeriodType(t.id)">{{ t.label }}</button>
          }
        </div>
      }

      <div class="period">
        <button type="button" class="icon-btn period__step" [disabled]="!older()" (click)="go(older())"
          [attr.aria-label]="older() ? 'Kỳ trước: ' + older()!.label : 'Không có kỳ trước'" [attr.title]="older()?.label ?? null">
          <app-icon name="chevronLeft" />
        </button>
        <label class="select" [class.select--compact]="compact()">
          <span class="sr-only">Kỳ báo cáo</span>
          <select [value]="state.selected()?.value ?? ''" (change)="state.setPeriod($any($event.target).value)"
            [disabled]="state.options().length === 0">
            @for (g of groups(); track g.year) {
              @if (g.year) {
                <optgroup [label]="g.year">
                  @for (o of g.options; track o.value) {
                    <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ optionLabel(o) }}</option>
                  }
                </optgroup>
              } @else {
                @for (o of g.options; track o.value) {
                  <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ optionLabel(o) }}</option>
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
        <span class="filters__label" [class.sr-only]="compact()">So với</span>
        <div class="seg" role="group" aria-label="So sánh với">
          @for (c of compares; track c.id) {
            <button type="button" [class.active]="state.compare() === c.id" [attr.aria-pressed]="state.compare() === c.id"
              [attr.aria-label]="compact() ? c.short + ' – ' + c.label : null" [attr.title]="compact() ? c.label : null"
              (click)="state.setCompare(c.id)">{{ compact() ? c.short : c.label }}</button>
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
    @media (pointer: coarse) { .period__step { width: 44px; height: 44px; } }
    /* Điện thoại: một dòng, cao tối đa 56px; ô chọn kỳ co giãn lấp chỗ trống. */
    @media (max-width: 600px) {
      .filters { flex-wrap: nowrap; gap: 4px; }
      .period { flex: 1; min-width: 0; }
      .period .select { flex: 1; min-width: 0; }
      .period select { width: 100%; }
      .seg button { padding: 0 10px; }
    }
  `,
})
export class FilterBar {
  protected readonly state = inject(DashboardState);

  protected readonly types: { id: PeriodType; label: string }[] = [
    { id: 'month', label: 'Tháng' },
    { id: 'quarter', label: 'Quý' },
    { id: 'year', label: 'Năm' },
  ];

  protected readonly compares: { id: CompareMode; label: string; short: string }[] = [
    { id: 'plan', label: 'Kế hoạch', short: 'KH' },
    { id: 'yoy', label: 'Cùng kỳ', short: 'CK' },
  ];

  /** Màn hẹp (điện thoại): dùng điều khiển gọn để bộ lọc nằm trong một dòng. */
  protected readonly compact = signal(false);
  /** Màn rất hẹp (dưới 380px): năm trong nhãn kỳ còn 2 chữ số. */
  private readonly tiny = signal(false);

  constructor() {
    const destroy = inject(DestroyRef);
    for (const [q, target] of [['(max-width: 600px)', this.compact], ['(max-width: 380px)', this.tiny]] as const) {
      const query = matchMedia(q);
      const update = () => target.set(query.matches);
      update();
      query.addEventListener('change', update);
      destroy.onDestroy(() => query.removeEventListener('change', update));
    }
  }

  /** Nhãn kỳ trong danh sách. Màn hẹp bỏ chữ "Tháng/Quý/Năm" vì ô loại kỳ đứng ngay bên cạnh; tiêu đề trang vẫn ghi đủ. */
  protected optionLabel(o: PeriodOption): string {
    if (!this.compact()) return o.label;
    const type = this.state.periodType();
    const year = this.tiny() ? String(o.year).slice(2) : String(o.year);
    return type === 'year' ? String(o.year) : type === 'quarter' ? `Q${o.index}/${year}` : `${o.index}/${year}`;
  }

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
