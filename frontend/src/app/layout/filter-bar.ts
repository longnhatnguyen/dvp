import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { DashboardState } from '../core/dashboard-state';
import { CompareMode, PeriodType } from '../core/models';
import { DEV_PERIODS, PERIOD_LABEL } from '../core/period-rules';
import { Icon } from '../shared/icon';
import { PeriodPicker } from './period-picker';

const COMPARE_LABEL: Record<CompareMode, string> = { prev: 'Kỳ trước', yoy: 'Cùng kỳ' };
const COMPARE_TITLE: Record<CompareMode, string> = { prev: 'So với kỳ liền trước', yoy: 'So với cùng kỳ năm trước' };

/**
 * Một hàng bộ lọc, áp cho mọi biểu đồ trên trang (contract v1.8 mục 15): kiểu kỳ (ô chọn, vì 9 kiểu + 2 kiểu đang
 * phát triển không vừa một nhóm nút), ô giá trị của kỳ, công tắc so sánh. Trạng thái nằm trên URL.
 * Điện thoại (≤600px): một nút tóm tắt "Tháng 12/2026 · Cùng kỳ", bấm mở bảng chọn ngay dưới thanh trên cùng,
 * để số liệu hiện ngay trong màn hình đầu.
 */
@Component({
  selector: 'app-filter-bar',
  imports: [NgTemplateOutlet, PeriodPicker, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(keydown.escape)': 'close(true)',
    '(document:pointerdown)': 'onDocumentPointer($event)',
  },
  template: `
    @if (compact()) {
      <button #trigger type="button" class="sum" aria-controls="filter-panel" [attr.aria-expanded]="open()" (click)="open.set(!open())">
        <app-icon name="calendar" [size]="16" class="sum__icon" />
        <span class="sum__lines">
          <span class="sum__text">{{ summary() }}</span>
          <span class="sum__cmp">So với {{ compareLabel[state.compare()].toLowerCase() }}</span>
        </span>
        <span class="sr-only">. Đổi kỳ báo cáo</span>
        <app-icon name="chevronDown" [size]="16" class="sum__chev" [class.sum__chev--open]="open()" />
      </button>
      @if (open()) {
        <div class="panel" id="filter-panel">
          <ng-container *ngTemplateOutlet="controls" />
          <button type="button" class="btn panel__done" (click)="close(true)">Xong</button>
        </div>
      }
    } @else {
      <ng-container *ngTemplateOutlet="controls" />
    }

    <ng-template #controls>
      <div class="filters" role="group" aria-label="Bộ lọc báo cáo">
        <label class="select">
          <span class="sr-only">Kiểu kỳ</span>
          <select (change)="setType($any($event.target).value)">
            @for (t of state.periodTypes(); track t) {
              <option [value]="t" [selected]="state.periodType() === t">{{ label[t] }}</option>
            }
            @for (t of dev; track t.id) { <option [value]="t.id" disabled>{{ t.label }} (đang phát triển)</option> }
          </select>
        </label>

        <app-period-picker class="filters__period" />

        <div class="seg filters__cmp" role="group" aria-label="So sánh với">
          @for (m of state.compareModes(); track m) {
            <button type="button" [class.active]="state.compare() === m" [attr.aria-pressed]="state.compare() === m"
              [title]="compareTitle[m]" (click)="state.setCompare(m)">{{ compareLabel[m] }}</button>
          }
          <button type="button" class="filters__soon" aria-disabled="true" title="So kế hoạch: Đang phát triển">Kế hoạch<span class="sr-only">: đang phát triển</span></button>
        </div>
      </div>
    </ng-template>
  `,
  styles: `
    .filters { display: flex; align-items: center; gap: 8px 12px; flex-wrap: wrap; }
    .filters__soon { opacity: 0.55; cursor: not-allowed; }
    @media (pointer: coarse) { .filters__cmp button { min-height: 38px; } }
    /* Điện thoại: nút tóm tắt kỳ một hàng; bảng chọn: hàng 1 kiểu kỳ + so sánh, hàng 2 ô kỳ trọn chiều ngang. */
    .sum {
      display: flex; align-items: center; gap: 8px; width: 100%; min-height: 44px; padding: 3px 10px;
      border: 1px solid var(--border-strong); border-radius: 10px; background: var(--surface);
      color: var(--text-1); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; text-align: left;
      &:hover, &[aria-expanded='true'] { background: var(--surface-2); }
    }
    .sum__icon, .sum__chev { flex: none; color: var(--text-3); }
    .sum__lines { display: grid; min-width: 0; line-height: 1.25; }
    .sum__text, .sum__cmp { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .sum__text { font-variant-numeric: tabular-nums; }
    .sum__cmp { font-size: 12px; font-weight: 500; color: var(--text-2); }
    .sum__chev { margin-left: auto; transition: transform 0.15s; }
    .sum__chev--open { transform: rotate(180deg); }
    @media (max-width: 420px) { .sum__icon { display: none; } }
    .panel {
      position: absolute; top: 100%; left: 0; right: 0; z-index: 25; display: grid; gap: 12px;
      padding: 12px var(--page-pad) 14px; background: var(--surface);
      border-bottom: 1px solid var(--border); box-shadow: 0 8px 16px rgba(0, 0, 0, 0.12);
    }
    .panel__done { justify-self: end; min-height: 44px; padding: 0 20px; }
    @media (max-width: 600px) {
      :host { display: block; min-width: 0; }
      .filters { gap: 10px 8px; justify-content: space-between; }
      .filters__period { order: 2; flex: 1 1 100%; min-width: 0; }
      .seg button { padding: 0 12px; }
      .filters__soon { display: none; }
    }
    @media (prefers-reduced-motion: reduce) { .sum__chev { transition: none; } }
  `,
})
export class FilterBar {
  protected readonly state = inject(DashboardState);
  protected readonly label = PERIOD_LABEL;
  protected readonly dev = DEV_PERIODS;
  protected readonly compareLabel = COMPARE_LABEL;
  protected readonly compareTitle = COMPARE_TITLE;

  /** Màn hẹp (điện thoại): bộ lọc thu về một nút tóm tắt kỳ. */
  protected readonly compact = signal(false);
  protected readonly open = signal(false);

  /** "Tháng 12/2026", "Lũy kế tháng 01–17/12/2026"… */
  protected readonly summary = computed(() => {
    const s = this.state.selectionLabel();
    return s ? s.charAt(0).toUpperCase() + s.slice(1) : 'Chọn kỳ';
  });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');

  constructor() {
    const destroy = inject(DestroyRef);
    const query = matchMedia('(max-width: 600px)');
    const update = () => {
      this.compact.set(query.matches);
      if (!query.matches) this.open.set(false);
    };
    update();
    query.addEventListener('change', update);
    destroy.onDestroy(() => query.removeEventListener('change', update));
  }

  close(returnFocus = false): void {
    if (!this.open()) return;
    this.open.set(false);
    if (returnFocus) this.trigger()?.nativeElement.focus();
  }

  protected onDocumentPointer(event: PointerEvent): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) this.close();
  }

  protected setType(type: string): void {
    if (this.state.periodTypes().includes(type as PeriodType)) this.state.setPeriodType(type as PeriodType);
  }
}
