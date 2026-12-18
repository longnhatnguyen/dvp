import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { DashboardState } from '../core/dashboard-state';
import { CompareMode, PeriodType } from '../core/models';
import { DEV_PERIODS, PERIOD_LABEL } from '../core/period-rules';
import { Icon } from '../shared/icon';
import { PeriodPicker } from './period-picker';
import { PeriodSheet } from './period-sheet';
import { SavedFilters } from './saved-filters';

const COMPARE_LABEL: Record<CompareMode, string> = { prev: 'Kỳ trước', yoy: 'Cùng kỳ' };
const COMPARE_TITLE: Record<CompareMode, string> = { prev: 'So với kỳ liền trước', yoy: 'So với cùng kỳ năm trước' };

/**
 * Một hàng bộ lọc, áp cho mọi biểu đồ trên trang (contract v1.8 mục 15): kiểu kỳ (ô chọn, vì 9 kiểu + 2 kiểu đang
 * phát triển không vừa một nhóm nút), ô giá trị của kỳ, công tắc so sánh. Trạng thái nằm trên URL.
 * Điện thoại (≤600px): một nút tóm tắt kỳ ở thanh trên, bấm mở bảng chọn trượt từ đáy (PeriodSheet), áp khi bấm
 * "Áp dụng". Số liệu vẫn hiện ngay trong màn hình đầu.
 */
/** Ngưỡng thu bộ lọc về nút tóm tắt: dưới mức này bộ lọc đầy đủ + tài khoản không vừa một hàng (khoảng 1100px có sidebar). */
const COMPACT_QUERY = '(max-width: 1100px)';
/** Bề rộng ô bật lên "Bộ lọc đã lưu". */
const SF_W = 340;

@Component({
  selector: 'app-filter-bar',
  imports: [NgTemplateOutlet, PeriodPicker, PeriodSheet, Icon, SavedFilters],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (compact()) {
      <button #trigger type="button" class="sum" aria-haspopup="dialog" [attr.aria-expanded]="open()" [disabled]="!state.selection()" (click)="open.set(true)">
        <app-icon name="calendar" [size]="16" class="sum__icon" />
        <span class="sum__lines">
          <span class="sum__text">{{ summary() }}</span>
          <span class="sum__cmp">So với {{ compareLabel[state.compare()].toLowerCase() }}</span>
        </span>
        <span class="sr-only">. Đổi kỳ báo cáo</span>
        <app-icon name="chevronDown" [size]="16" class="sum__chev" />
      </button>
      @if (open()) { <app-period-sheet (closed)="close()" /> }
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

        <!-- Contract 17.1: bộ lọc đã lưu. Popover API: trình duyệt lo Esc, bấm ra ngoài để đóng, lớp trên cùng. -->
        <button #sfBtn type="button" class="btn sf-btn" popovertarget="saved-filters-pop" aria-haspopup="dialog" [attr.aria-expanded]="sfOpen()"
          [disabled]="!state.selection()" aria-label="Bộ lọc đã lưu" title="Bộ lọc đã lưu">
          <app-icon name="bookmark" [size]="16" /><span class="sf-btn__label" aria-hidden="true">Bộ lọc đã lưu</span>
        </button>
        <div #sfPop id="saved-filters-pop" popover class="sf-pop" role="dialog" aria-label="Bộ lọc đã lưu" (beforetoggle)="placeSaved($event)" (toggle)="sfToggled($event)">
          @if (sfOpen()) {
            <app-saved-filters [selection]="state.selection()" [compare]="state.compare()" (applied)="closeSaved()" />
          }
        </div>
      </div>
    </ng-template>
  `,
  styles: `
    .filters { display: flex; align-items: center; gap: 8px 12px; flex-wrap: wrap; }
    .filters__soon { opacity: 0.55; cursor: not-allowed; }
    .sf-btn { min-height: 38px; font-size: 13px; color: var(--text-1); }
    /* Màn vừa (1101–1399px): chỉ còn biểu tượng để thanh lọc vẫn một hàng. */
    @media (max-width: 1399px) { .sf-btn { padding: 0 10px; } .sf-btn__label { display: none; } }
    .sf-pop {
      position: fixed; inset: auto; margin: 0; width: ${SF_W}px; max-height: min(520px, calc(100dvh - 96px)); overflow-y: auto;
      padding: 10px; border: 1px solid var(--border-strong); border-radius: 10px; background: var(--surface); color: var(--text-1);
      box-shadow: 0 10px 30px rgba(10, 15, 40, 0.18);
    }
    @media (pointer: coarse) { .filters__cmp button { min-height: 38px; } }
    /* Điện thoại: nút tóm tắt kỳ, hai dòng (kỳ, so sánh) căn giữa theo chiều dọc trong 44px. */
    .sum {
      display: flex; align-items: center; gap: 8px; width: 100%; height: 44px; padding: 0 8px 0 12px;
      border: 1px solid var(--border-strong); border-radius: 10px; background: var(--surface);
      color: var(--text-1); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; text-align: left;
      &:hover, &[aria-expanded='true'] { background: var(--surface-2); }
      &:disabled { cursor: default; color: var(--text-3); }
    }
    .sum__icon, .sum__chev { flex: none; color: var(--text-3); }
    .sum__lines { display: grid; gap: 1px; min-width: 0; line-height: 1.2; }
    .sum__text, .sum__cmp { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .sum__text { font-variant-numeric: tabular-nums; }
    .sum__cmp { font-size: 12px; font-weight: 500; color: var(--text-2); }
    .sum__chev { margin-left: auto; }
    @media (max-width: 420px) { .sum__icon { display: none; } }
    @media (max-width: 1100px) { :host { display: block; min-width: 0; } }
    /* Máy tính bảng, laptop hẹp: nút gọn theo nội dung, không kéo hết hàng. */
    @media (min-width: 601px) and (max-width: 1100px) { .sum { width: auto; max-width: 340px; } }
  `,
})
export class FilterBar {
  protected readonly state = inject(DashboardState);
  protected readonly label = PERIOD_LABEL;
  protected readonly dev = DEV_PERIODS;
  protected readonly compareLabel = COMPARE_LABEL;
  protected readonly compareTitle = COMPARE_TITLE;

  /** Màn hẹp (điện thoại, máy tính bảng, laptop ≤1100px): bộ lọc đầy đủ không vừa một hàng nên thu về một nút tóm tắt kỳ. */
  protected readonly compact = signal(false);
  protected readonly open = signal(false);

  /** "Tháng 12/2026", "Lũy kế tháng 01–17/12/2026"… */
  protected readonly summary = computed(() => {
    const s = this.state.selectionLabel();
    return s ? s.charAt(0).toUpperCase() + s.slice(1) : 'Chọn kỳ';
  });

  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');

  /** Ô "Bộ lọc đã lưu" đang mở: chỉ dựng nội dung (và tải danh sách) khi mở. */
  protected readonly sfOpen = signal(false);
  private readonly injector = inject(Injector);
  private readonly sfBtn = viewChild<ElementRef<HTMLButtonElement>>('sfBtn');
  private readonly sfPop = viewChild<ElementRef<HTMLElement>>('sfPop');

  /** Đặt ô ngay dưới nút, canh phải theo nút, không tràn khỏi màn. */
  protected placeSaved(e: Event): void {
    if ((e as ToggleEvent).newState !== 'open') return;
    const r = this.sfBtn()?.nativeElement.getBoundingClientRect();
    const s = this.sfPop()?.nativeElement.style;
    if (!r || !s) return;
    s.top = `${r.bottom + 6}px`;
    s.left = `${Math.min(Math.max(8, r.right - SF_W), innerWidth - SF_W - 8)}px`;
  }

  protected sfToggled(e: Event): void {
    const open = (e as ToggleEvent).newState === 'open';
    this.sfOpen.set(open);
    // Đưa focus vào ô vừa mở để đi tiếp bằng bàn phím.
    if (open) afterNextRender(() => this.sfPop()?.nativeElement.querySelector<HTMLElement>('button:not(:disabled), input')?.focus(), { injector: this.injector });
  }

  protected closeSaved(): void {
    this.sfPop()?.nativeElement.hidePopover();
    this.sfBtn()?.nativeElement.focus();
  }

  constructor() {
    const destroy = inject(DestroyRef);
    const query = matchMedia(COMPACT_QUERY);
    const update = () => {
      this.compact.set(query.matches);
      if (!query.matches) this.open.set(false);
    };
    update();
    query.addEventListener('change', update);
    destroy.onDestroy(() => query.removeEventListener('change', update));
  }

  /** Bảng đã đóng (áp dụng hoặc bỏ): trả focus về nút tóm tắt, kể cả trên Safari vốn không focus nút khi chạm. */
  protected close(): void {
    this.open.set(false);
    this.trigger()?.nativeElement.focus();
  }

  protected setType(type: string): void {
    if (this.state.periodTypes().includes(type as PeriodType)) this.state.setPeriodType(type as PeriodType);
  }
}
