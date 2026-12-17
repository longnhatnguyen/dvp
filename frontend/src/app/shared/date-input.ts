import {
  ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild,
} from '@angular/core';
import { Icon } from './icon';
import { addDays, vnDay } from '../features/admin/audit-time';
import { parseDay } from './date-parse';

/** Một ô trong lưới lịch. */
interface Cell { day: string; label: number; outside: boolean; disabled: boolean; today: boolean; selected: boolean }

const WEEKDAYS = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
let nextId = 0;

function parts(day: string): [number, number, number] {
  const [y, m, d] = day.split('-').map(Number);
  return [y, m, d];
}
function iso(y: number, m: number, d: number): string {
  return new Date(Date.UTC(y, m - 1, d)).toISOString().slice(0, 10);
}
/** Thứ trong tuần, tuần bắt đầu thứ Hai: 0 = T2 … 6 = CN. */
function weekday(day: string): number {
  return (new Date(`${day}T00:00:00Z`).getUTCDay() + 6) % 7;
}
function addMonths(day: string, n: number): string {
  const [y, m, d] = parts(day);
  const last = new Date(Date.UTC(y, m - 1 + n + 1, 0)).getUTCDate();
  return iso(y, m + n, Math.min(d, last));
}

/**
 * Ô chọn ngày thay cho <input type="date">: lịch gốc của trình duyệt không tuỳ biến được giao diện.
 * Giá trị vào/ra là "yyyy-MM-dd" (rỗng = chưa chọn), giống input date. Vẫn gõ tay được dạng dd/mm/yyyy.
 * Lịch nằm trong popover (top layer) nên không bị khung cha cắt; Esc hoặc bấm ra ngoài để đóng.
 */
@Component({
  selector: 'app-date-input',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="di" #anchor>
      <input #field class="input di__field" type="text" inputmode="numeric" autocomplete="off" spellcheck="false"
        placeholder="dd/mm/yyyy" [id]="inputId()" [value]="display()" [disabled]="disabled()"
        [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy() || null"
        (change)="onTyped(field)" (keydown.alt.arrowdown)="$event.preventDefault(); openCalendar()" />
      <button #trigger type="button" class="di__btn" [disabled]="disabled()" [attr.popovertarget]="popId"
        [attr.aria-expanded]="open()" [attr.aria-controls]="popId" aria-haspopup="dialog" aria-label="Chọn ngày trên lịch">
        <app-icon name="calendar" [size]="18" />
      </button>
    </div>

    <div #pop popover="auto" class="cal" role="dialog" [id]="popId" [attr.aria-label]="'Chọn ngày, ' + title()"
      (beforetoggle)="onBeforeToggle($event)" (toggle)="onToggle($event)"
      (keydown.escape)="$event.stopPropagation(); pop.hidePopover()">
      <div class="cal__head">
        <button type="button" class="cal__nav" (click)="shift(-12)" aria-label="Năm trước"><app-icon name="chevronsLeft" [size]="16" /></button>
        <button type="button" class="cal__nav" (click)="shift(-1)" aria-label="Tháng trước"><app-icon name="chevronLeft" [size]="16" /></button>
        <span class="cal__title" aria-live="polite">{{ title() }}</span>
        <button type="button" class="cal__nav" (click)="shift(1)" aria-label="Tháng sau"><app-icon name="chevronRight" [size]="16" /></button>
        <button type="button" class="cal__nav" (click)="shift(12)" aria-label="Năm sau"><app-icon name="chevronsRight" [size]="16" /></button>
      </div>

      <table class="cal__grid" role="grid" (keydown)="onGridKey($event)">
        <thead><tr>@for (w of weekdays; track w) { <th scope="col" [class.cal__we]="w === 'CN'">{{ w }}</th> }</tr></thead>
        <tbody>
          @for (row of weeks(); track $index) {
            <tr>
              @for (c of row; track c.day) {
                <td role="gridcell" [attr.aria-selected]="c.selected">
                  <button type="button" class="cal__day" [attr.data-day]="c.day" [tabindex]="c.day === cursor() ? 0 : -1"
                    [class.is-outside]="c.outside" [class.is-today]="c.today" [class.is-selected]="c.selected"
                    [disabled]="c.disabled" [attr.aria-label]="ariaDay(c.day)" [attr.aria-current]="c.today ? 'date' : null"
                    (click)="pick(c.day)">{{ c.label }}</button>
                </td>
              }
            </tr>
          }
        </tbody>
      </table>

      <div class="cal__foot">
        @if (clearable()) {
          <button type="button" class="cal__link" (click)="pick('')" [disabled]="!value()">Xoá</button>
        }
        <button type="button" class="cal__link cal__link--strong" (click)="pick(today)" [disabled]="outOfRange(today)">Hôm nay</button>
      </div>
    </div>
  `,
  styles: `
    :host { display: block; }
    .di { position: relative; }
    .di__field { min-height: 40px; padding-right: 46px; font-variant-numeric: tabular-nums; }
    @media (pointer: coarse) { .di__field { min-height: 44px; } }
    .di__btn {
      position: absolute; top: 4px; right: 4px; bottom: 4px; width: 36px;
      display: grid; place-items: center;
      border: 0; border-radius: 6px; background: transparent; color: var(--text-3); cursor: pointer;
      transition: background 0.12s, color 0.12s;
      &:hover:not(:disabled), &[aria-expanded='true'] { background: var(--surface-2); color: var(--text-1); }
      &:disabled { cursor: not-allowed; opacity: 0.5; }
    }

    .cal {
      position: fixed; inset: auto; margin: 0;
      width: 296px; padding: 12px;
      border: 1px solid var(--border); border-radius: 14px;
      background: var(--surface); color: var(--text-1);
      box-shadow: 0 1px 2px rgba(16, 24, 40, 0.06), 0 16px 40px rgba(16, 24, 40, 0.16);
      opacity: 1; transform: none;
      transition: opacity 0.14s ease, transform 0.14s ease, overlay 0.14s allow-discrete, display 0.14s allow-discrete;
      @starting-style { opacity: 0; transform: translateY(-4px); }
    }
    .cal:not(:popover-open) { opacity: 0; transform: translateY(-4px); }

    .cal__head { display: flex; align-items: center; gap: 2px; margin-bottom: 8px; }
    .cal__title { flex: 1; text-align: center; font-size: 14px; font-weight: 650; font-variant-numeric: tabular-nums; }
    .cal__nav {
      display: grid; place-items: center; width: 30px; height: 30px;
      border: 0; border-radius: 8px; background: transparent; color: var(--text-2); cursor: pointer;
      &:hover { background: var(--surface-2); color: var(--text-1); }
    }

    .cal__grid { width: 100%; border-collapse: separate; border-spacing: 2px; table-layout: fixed; }
    th { padding: 4px 0 6px; font-size: 11px; font-weight: 600; letter-spacing: 0.04em; color: var(--text-3); text-align: center; }
    th.cal__we { color: var(--critical-text); opacity: 0.8; }
    td { padding: 0; text-align: center; }

    .cal__day {
      position: relative; width: 100%; aspect-ratio: 1; max-height: 36px;
      border: 0; border-radius: 9px; background: transparent; color: var(--text-1);
      font-size: 13px; font-weight: 500; font-variant-numeric: tabular-nums; cursor: pointer;
      transition: background 0.1s, color 0.1s;
      &:hover:not(:disabled):not(.is-selected) { background: var(--surface-2); }
      &:focus-visible { outline: 2px solid var(--brand-accent); outline-offset: 1px; }
      &.is-outside { color: var(--text-3); opacity: 0.55; }
      &.is-today:not(.is-selected) { color: var(--brand-accent); font-weight: 700; }
      &.is-today::after {
        content: ''; position: absolute; left: 50%; bottom: 4px; width: 4px; height: 4px; margin-left: -2px;
        border-radius: 50%; background: currentColor;
      }
      &.is-selected { background: var(--brand); color: #fff; font-weight: 650; }
      &:disabled { color: var(--text-3); opacity: 0.35; cursor: not-allowed; }
    }
    :host-context([data-theme='dark']) .cal__day.is-selected { background: var(--brand-accent); color: #0b1220; }

    .cal__foot { display: flex; justify-content: space-between; margin-top: 8px; padding-top: 8px; border-top: 1px solid var(--border); }
    .cal__link {
      padding: 6px 10px; border: 0; border-radius: 8px; background: transparent;
      color: var(--text-2); font-size: 13px; font-weight: 500; cursor: pointer;
      &:hover:not(:disabled) { background: var(--surface-2); color: var(--text-1); }
      &:disabled { opacity: 0.4; cursor: not-allowed; }
    }
    .cal__link--strong { margin-left: auto; color: var(--brand-accent); font-weight: 600; }

    @media (prefers-reduced-motion: reduce) { .cal, .cal__day { transition: none; } }
  `,
})
export class DateInput {
  readonly inputId = input.required<string>();
  /** "yyyy-MM-dd" hoặc rỗng. */
  readonly value = input('');
  readonly min = input('');
  readonly max = input('');
  readonly disabled = input(false);
  readonly invalid = input(false);
  readonly describedBy = input('');
  /** Hiện nút "Xoá" để trả về rỗng (vd. "Từ ngày" để trống cho máy chủ tự chọn). */
  readonly clearable = input(false);
  readonly valueChange = output<string>();

  protected readonly weekdays = WEEKDAYS;
  protected readonly today = vnDay();
  protected readonly popId = `date-pop-${++nextId}`;
  protected readonly open = signal(false);
  /** Ngày đang được focus trong lưới; tháng hiển thị đi theo ngày này. */
  protected readonly cursor = signal(this.today);

  private readonly injector = inject(Injector);
  private readonly anchor = viewChild.required<ElementRef<HTMLElement>>('anchor');
  private readonly pop = viewChild.required<ElementRef<HTMLElement>>('pop');
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');

  protected readonly display = computed(() => {
    const v = this.value();
    if (!v) return '';
    const [y, m, d] = v.split('-');
    return `${d}/${m}/${y}`;
  });

  protected readonly title = computed(() => {
    const [y, m] = parts(this.cursor());
    return `Tháng ${m}, ${y}`;
  });

  protected readonly weeks = computed<Cell[][]>(() => {
    const [y, m] = parts(this.cursor());
    const first = iso(y, m, 1);
    const start = addDays(first, -weekday(first));
    const sel = this.value();
    const rows: Cell[][] = [];
    for (let r = 0; r < 6; r++) {
      const row: Cell[] = [];
      for (let c = 0; c < 7; c++) {
        const day = addDays(start, r * 7 + c);
        row.push({
          day, label: parts(day)[2], outside: parts(day)[1] !== m,
          disabled: this.outOfRange(day), today: day === this.today, selected: day === sel,
        });
      }
      rows.push(row);
    }
    return rows;
  });

  protected outOfRange(day: string): boolean {
    return (!!this.min() && day < this.min()) || (!!this.max() && day > this.max());
  }

  protected ariaDay(day: string): string {
    const [y, m, d] = parts(day);
    return `Ngày ${d} tháng ${m} năm ${y}`;
  }

  /** Alt+↓ trong ô nhập. Nút lịch mở bằng popovertarget để trình duyệt tự lo bật/tắt và trả focus. */
  protected openCalendar(): void {
    if (!this.disabled()) this.pop().nativeElement.showPopover();
  }

  /** Trước khi hiện: đưa lưới về tháng của ngày đang chọn (hoặc hôm nay) để lần render đầu đã đúng tháng. */
  protected onBeforeToggle(e: Event): void {
    if ((e as ToggleEvent).newState !== 'open') return;
    const start = this.value() || (this.outOfRange(this.today) ? this.max() || this.min() : this.today);
    this.cursor.set(start || this.today);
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
      // Mở bằng Alt+↓ thì không có invoker để trình duyệt trả focus: tự đưa về nút lịch để bàn phím không bị lạc.
      if (document.activeElement === document.body) this.trigger().nativeElement.focus();
    }
  }

  private readonly reposition = () => { if (this.open()) this.place(); };

  /** Đặt lịch dưới ô nhập, canh trái; thiếu chỗ phía dưới thì lật lên trên, không tràn mép phải. */
  private place(): void {
    const a = this.anchor().nativeElement.getBoundingClientRect();
    const pop = this.pop().nativeElement;
    const h = pop.offsetHeight, w = pop.offsetWidth, gap = 6;
    const below = a.bottom + gap + h <= innerHeight || a.top - gap - h < 0;
    pop.style.top = `${Math.max(8, below ? a.bottom + gap : a.top - gap - h)}px`;
    pop.style.left = `${Math.max(8, Math.min(a.left, innerWidth - w - 8))}px`;
  }

  protected shift(months: number): void {
    this.moveCursor(addMonths(this.cursor(), months), false);
  }

  protected pick(day: string): void {
    if (day && this.outOfRange(day)) return;
    this.pop().nativeElement.hidePopover();
    if (day !== this.value()) this.valueChange.emit(day);
  }

  protected onTyped(field: HTMLInputElement): void {
    const text = field.value.trim();
    if (!text) {
      if (this.clearable() && this.value()) this.valueChange.emit('');
      else field.value = this.display();
      return;
    }
    const day = parseDay(text);
    if (day && day !== this.value()) this.valueChange.emit(day);
    else field.value = this.display(); // gõ sai: trả lại giá trị cũ thay vì giữ chữ không hợp lệ
  }

  protected onGridKey(e: KeyboardEvent): void {
    const c = this.cursor();
    const moves: Record<string, () => string> = {
      ArrowLeft: () => addDays(c, -1),
      ArrowRight: () => addDays(c, 1),
      ArrowUp: () => addDays(c, -7),
      ArrowDown: () => addDays(c, 7),
      Home: () => addDays(c, -weekday(c)),
      End: () => addDays(c, 6 - weekday(c)),
      PageUp: () => addMonths(c, e.shiftKey ? -12 : -1),
      PageDown: () => addMonths(c, e.shiftKey ? 12 : 1),
    };
    const go = moves[e.key];
    if (!go) return;
    e.preventDefault();
    this.moveCursor(go(), true);
  }

  private moveCursor(day: string, focus: boolean): void {
    this.cursor.set(day);
    if (focus) this.focusCursor();
    // Số hàng tuần đổi theo tháng nhưng lưới luôn 6 hàng, nên chiều cao không đổi; vẫn đặt lại cho chắc khi lật lên trên.
    afterNextRender(() => this.place(), { injector: this.injector });
  }

  private focusCursor(): void {
    afterNextRender(() => {
      const btn = this.pop().nativeElement.querySelector<HTMLButtonElement>(`[data-day="${this.cursor()}"]`);
      btn?.focus();
    }, { injector: this.injector });
  }
}
