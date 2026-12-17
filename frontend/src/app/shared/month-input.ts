import {
  ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild,
} from '@angular/core';
import { Icon } from './icon';
import { addMonths, vnMonth } from '../features/sync/sync-rules';

let nextId = 0;

/**
 * Ô chọn tháng thay cho <input type="month"> (lịch gốc của trình duyệt không tuỳ biến được).
 * Giá trị vào/ra "yyyy-MM". Dùng chung khung lịch .cal* trong styles.scss với app-date-input.
 */
@Component({
  selector: 'app-month-input',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button #trigger type="button" class="input mi" [attr.popovertarget]="popId" [attr.aria-expanded]="open()"
      aria-haspopup="dialog" [attr.aria-label]="label() + ': tháng ' + display()">
      <span class="mi__text">Tháng {{ display() }}</span>
      <app-icon name="calendar" [size]="18" />
    </button>

    <div #pop popover="auto" class="cal" role="dialog" [id]="popId" [attr.aria-label]="'Chọn tháng, năm ' + year()"
      (beforetoggle)="onBeforeToggle($event)" (toggle)="onToggle($event)"
      (keydown.escape)="$event.stopPropagation(); pop.hidePopover()">
      <div class="cal__head">
        <button type="button" class="cal__nav" (click)="shift(-12, false)" [disabled]="!!min() && year() <= +min().slice(0, 4)" aria-label="Năm trước">
          <app-icon name="chevronLeft" [size]="16" />
        </button>
        <span class="cal__title" aria-live="polite">Năm {{ year() }}</span>
        <button type="button" class="cal__nav" (click)="shift(12, false)" [disabled]="!!max() && year() >= +max().slice(0, 4)" aria-label="Năm sau">
          <app-icon name="chevronRight" [size]="16" />
        </button>
      </div>

      <div class="cal__months" role="grid" (keydown)="onGridKey($event)">
        @for (c of months(); track c.month) {
          <button type="button" role="gridcell" class="cal__day cal__day--month" [attr.data-month]="c.month"
            [tabindex]="c.month === cursor() ? 0 : -1" [class.is-today]="c.current" [class.is-selected]="c.selected"
            [attr.aria-selected]="c.selected" [disabled]="c.disabled" [attr.aria-label]="'Tháng ' + c.label + ' năm ' + year()"
            [attr.aria-current]="c.current ? 'date' : null" (click)="pick(c.month)">Th {{ c.label }}</button>
        }
      </div>

      <div class="cal__foot">
        <button type="button" class="cal__link cal__link--strong" (click)="pick(current)" [disabled]="outOfRange(current)">Tháng này</button>
      </div>
    </div>
  `,
  styles: `
    :host { display: block; }
    .mi {
      display: inline-flex; align-items: center; justify-content: space-between; gap: 10px;
      width: 100%; min-height: 40px; padding: 0 10px 0 12px; white-space: nowrap;
      font-size: 14px; font-weight: 500; text-align: left; cursor: pointer;
      font-variant-numeric: tabular-nums;
      .icon { color: var(--text-3); }
      &:hover .icon, &[aria-expanded='true'] .icon { color: var(--text-1); }
      &[aria-expanded='true'] { border-color: var(--brand-accent); }
    }
    @media (pointer: coarse) { .mi { min-height: 44px; } }
  `,
})
export class MonthInput {
  /** "yyyy-MM". */
  readonly value = input.required<string>();
  readonly min = input('');
  readonly max = input('');
  /** Tên trường cho trình đọc màn hình. */
  readonly label = input('Tháng');
  readonly valueChange = output<string>();

  protected readonly current = vnMonth();
  protected readonly popId = `month-pop-${++nextId}`;
  protected readonly open = signal(false);
  protected readonly cursor = signal(this.current);
  protected readonly year = computed(() => +this.cursor().slice(0, 4));

  private readonly injector = inject(Injector);
  private readonly pop = viewChild.required<ElementRef<HTMLElement>>('pop');
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');

  protected readonly display = computed(() => {
    const [y, m] = this.value().split('-');
    return y && m ? `${m}/${y}` : '—';
  });

  protected readonly months = computed(() => {
    const y = this.year();
    return Array.from({ length: 12 }, (_, i) => {
      const month = `${y}-${String(i + 1).padStart(2, '0')}`;
      return {
        month, label: i + 1, current: month === this.current, selected: month === this.value(), disabled: this.outOfRange(month),
      };
    });
  });

  protected outOfRange(month: string): boolean {
    return (!!this.min() && month < this.min()) || (!!this.max() && month > this.max());
  }

  protected onBeforeToggle(e: Event): void {
    if ((e as ToggleEvent).newState === 'open') this.cursor.set(this.value() || this.current);
  }

  protected onToggle(e: Event): void {
    const opened = (e as ToggleEvent).newState === 'open';
    this.open.set(opened);
    if (opened) {
      this.place();
      this.focusCursor();
      addEventListener('scroll', this.reposition, { capture: true, passive: true });
      addEventListener('resize', this.reposition, { passive: true });
    } else {
      removeEventListener('scroll', this.reposition, { capture: true });
      removeEventListener('resize', this.reposition);
    }
  }

  private readonly reposition = () => { if (this.open()) this.place(); };

  /** Dưới nút, canh trái; thiếu chỗ phía dưới thì lật lên, không tràn mép phải. */
  private place(): void {
    const a = this.trigger().nativeElement.getBoundingClientRect();
    const pop = this.pop().nativeElement;
    const h = pop.offsetHeight, w = pop.offsetWidth, gap = 6;
    const below = a.bottom + gap + h <= innerHeight || a.top - gap - h < 0;
    pop.style.top = `${Math.max(8, below ? a.bottom + gap : a.top - gap - h)}px`;
    pop.style.left = `${Math.max(8, Math.min(a.left, innerWidth - w - 8))}px`;
  }

  protected shift(n: number, focus: boolean): void {
    let next = addMonths(this.cursor(), n);
    if (this.max() && next > this.max()) next = this.max();
    if (this.min() && next < this.min()) next = this.min();
    this.cursor.set(next);
    if (focus) this.focusCursor();
  }

  protected pick(month: string): void {
    if (this.outOfRange(month)) return;
    this.pop().nativeElement.hidePopover();
    if (month !== this.value()) this.valueChange.emit(month);
  }

  protected onGridKey(e: KeyboardEvent): void {
    const step: Record<string, number> = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -3, ArrowDown: 3, PageUp: -12, PageDown: 12 };
    const n = step[e.key];
    if (n === undefined) return;
    e.preventDefault();
    this.shift(n, true);
  }

  private focusCursor(): void {
    afterNextRender(() => {
      this.pop().nativeElement.querySelector<HTMLButtonElement>(`[data-month="${this.cursor()}"]`)?.focus();
    }, { injector: this.injector });
  }
}
