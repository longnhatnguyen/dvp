import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, computed, inject, output, signal, viewChild } from '@angular/core';
import { DashboardState } from '../core/dashboard-state';
import { CompareMode, PeriodType } from '../core/models';
import {
  DEV_PERIODS, PERIOD_LABEL, PeriodSel, addDays, compareModesFor, cumulativeStart, dmy, effectiveCompare, isCumulative, optionHeadline,
  periodOptions, periodUrl, resolvePeriod, spanDays,
} from '../core/period-rules';
import { DateInput } from '../shared/date-input';
import { Icon } from '../shared/icon';
import { SavedFilters } from './saved-filters';

const COMPARE_LABEL: Record<CompareMode, string> = { prev: 'Kỳ trước', yoy: 'Cùng kỳ' };
/** Kéo bảng xuống quá số px này thì đóng (bỏ thay đổi). */
const DRAG_CLOSE = 80;

/**
 * Bảng chọn kỳ trượt từ đáy, chỉ dùng trên điện thoại (≤600px). Mọi lựa chọn là bản nháp cục bộ, chỉ ghi lên URL khi bấm
 * "Áp dụng"; đóng bằng ✕, nền mờ, Esc hoặc kéo xuống thì bỏ nháp. `<dialog>.showModal()` lo bẫy focus và nền mờ.
 * Cha tạo component khi mở và bỏ nó khỏi DOM khi nhận `closed`.
 */
@Component({
  selector: 'app-period-sheet',
  imports: [DateInput, Icon, SavedFilters],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog #dlg class="sheet" aria-labelledby="ps-title" aria-modal="true" (close)="closed.emit()" (click)="onDialogClick($event)">
      <div class="in" [style.transform]="drag() ? 'translateY(' + drag() + 'px)' : null">
        <header class="head" (pointerdown)="dragStart($event)" (pointermove)="dragMove($event)" (pointerup)="dragEnd()" (pointercancel)="drag.set(0)">
          <span class="grip" aria-hidden="true"></span>
          <h2 id="ps-title">Chọn kỳ báo cáo</h2>
          <button type="button" class="icon-btn" aria-label="Đóng, không áp dụng" (click)="dlg.close()"><app-icon name="close" /></button>
        </header>

        @if (sel(); as s) {
          <div class="body">
            <fieldset class="grp">
              <legend class="lbl">Kiểu kỳ</legend>
              <div class="chips">
                @for (t of state.periodTypes(); track t) {
                  <label class="chip"><input type="radio" name="ps-type" [checked]="s.type === t" (change)="setType(t)" />{{ label[t] }}</label>
                }
              </div>
              <p class="note">{{ devNote }}: đang phát triển</p>
            </fieldset>

            <div class="grp">
              @switch (kind()) {
                @case ('custom') {
                  @if (s.type === 'custom') {
                    <label class="lbl" for="ps-from">Từ ngày</label>
                    <app-date-input inputId="ps-from" [value]="s.from" [min]="range()?.dataStart ?? ''" [max]="s.to" (valueChange)="setRange($event, s.to)" />
                    <label class="lbl lbl--gap" for="ps-to">Đến ngày</label>
                    <app-date-input inputId="ps-to" [value]="s.to" [min]="s.from" [max]="range()?.dataEnd ?? ''" (valueChange)="setRange(s.from, $event)" />
                    <p class="note" [class.err]="!!customError()">{{ customError() || hint() }}</p>
                  }
                }
                @case ('day') {
                  @if (dated(); as d) {
                    <label class="lbl" for="ps-date">Ngày</label>
                    <div class="step">
                      <button type="button" class="nav" [disabled]="d.date <= (range()?.dataStart ?? '')" (click)="shiftDay(-1)" aria-label="Ngày trước"><app-icon name="chevronLeft" /></button>
                      <app-date-input class="grow" inputId="ps-date" [value]="d.date" [min]="range()?.dataStart ?? ''" [max]="range()?.dataEnd ?? ''" (valueChange)="setDate($event)" />
                      <button type="button" class="nav" [disabled]="d.date >= (range()?.dataEnd ?? '')" (click)="shiftDay(1)" aria-label="Ngày sau"><app-icon name="chevron" /></button>
                    </div>
                  }
                }
                @case ('cumulative') {
                  @if (dated(); as d) {
                    <label class="lbl" for="ps-date">Đến ngày</label>
                    <app-date-input inputId="ps-date" [value]="d.date" [min]="range()?.dataStart ?? ''" [max]="range()?.dataEnd ?? ''" (valueChange)="setDate($event)" />
                    <p class="note">{{ hint() }}</p>
                  }
                }
                @default {
                  <label class="lbl" for="ps-period">Kỳ</label>
                  <div class="step">
                    <button type="button" class="nav" [disabled]="!older()" (click)="go(older())" [attr.aria-label]="older() ? 'Kỳ trước: ' + older()!.label : 'Không có kỳ trước'">
                      <app-icon name="chevronLeft" />
                    </button>
                    <div class="cur">
                      <span class="cur__main" aria-hidden="true">{{ head().main }}<app-icon name="chevronDown" [size]="14" /></span>
                      @if (head().sub) { <span class="cur__sub" aria-hidden="true">{{ head().sub }}</span> }
                      <select id="ps-period" (change)="go(options()[$any($event.target).selectedIndex])">
                        @for (o of options(); track o.value) { <option [selected]="o.value === current()?.value">{{ o.label }}</option> }
                      </select>
                    </div>
                    <button type="button" class="nav" [disabled]="!newer()" (click)="go(newer())" [attr.aria-label]="newer() ? 'Kỳ sau: ' + newer()!.label : 'Không có kỳ sau'">
                      <app-icon name="chevron" />
                    </button>
                  </div>
                }
              }
              @if (apiError(); as e) { <p class="note err" role="alert">{{ e }}</p> }
            </div>

            <fieldset class="grp">
              <legend class="lbl">So sánh với</legend>
              <div class="seg">
                @for (m of compareModes(); track m) {
                  <label><input type="radio" name="ps-cmp" [checked]="compare() === m" (change)="cmp.set(m)" />{{ compareLabel[m] }}</label>
                }
              </div>
            </fieldset>

            <!-- Contract 17.1: bộ lọc đã lưu. Mở ngay trong bảng (không mở hộp thoại lồng); "Lưu" lưu bản nháp đang chọn. -->
            <section class="grp saved">
              <button type="button" class="saved__toggle" [attr.aria-expanded]="showSaved()" aria-controls="ps-saved" (click)="showSaved.set(!showSaved())">
                <app-icon name="bookmark" [size]="16" /><span>Bộ lọc đã lưu</span>
                <app-icon name="chevronDown" [size]="16" class="saved__chev" [class.saved__chev--open]="showSaved()" />
              </button>
              @if (showSaved()) {
                <app-saved-filters id="ps-saved" [selection]="sel()" [compare]="compare()" (applied)="dlg.close()" />
              }
            </section>
          </div>
          <footer class="foot">
            <button type="button" class="btn btn--primary btn--block" [disabled]="!!customError()" (click)="apply()">Áp dụng</button>
          </footer>
        } @else {
          <p class="body note">Chưa tải được danh sách kỳ.</p>
        }
      </div>
    </dialog>

  `,
  styleUrl: './period-sheet.scss',
})
export class PeriodSheet {
  readonly closed = output<void>();

  protected readonly state = inject(DashboardState);
  protected readonly label = PERIOD_LABEL;
  protected readonly devNote = DEV_PERIODS.map(d => d.label).join(', ');
  protected readonly compareLabel = COMPARE_LABEL;
  protected readonly range = this.state.range;

  /** Bản nháp: kỳ và kiểu so sánh, khởi tạo từ bộ lọc đang áp. */
  protected readonly sel = signal<PeriodSel | null>(this.state.selection());
  protected readonly cmp = signal<CompareMode>(this.state.compare());

  protected readonly compareModes = computed(() => {
    const meta = this.state.meta.hasValue() ? this.state.meta.value().compareModes : undefined;
    return compareModesFor(this.sel()?.type ?? 'month', meta ?? undefined);
  });
  protected readonly compare = computed(() => effectiveCompare(this.sel()?.type ?? 'month', this.cmp()));

  protected readonly options = computed(() => {
    const s = this.sel(), r = this.range();
    return s && r && 'index' in s ? periodOptions(s.type, r) : [];
  });
  protected readonly current = computed(() => {
    const s = this.sel();
    return s && 'index' in s ? (this.options().find(o => o.year === s.year && o.index === s.index) ?? null) : null;
  });
  private readonly at = computed(() => this.options().indexOf(this.current()!));
  protected readonly older = computed(() => (this.at() < 0 ? null : (this.options()[this.at() + 1] ?? null)));
  protected readonly newer = computed(() => (this.at() <= 0 ? null : (this.options()[this.at() - 1] ?? null)));
  protected readonly head = computed(() => {
    const o = this.current();
    return o ? optionHeadline(o, this.range()?.dataEnd ?? '') : { main: '', sub: '' };
  });

  protected readonly kind = computed(() => {
    const t = this.sel()?.type;
    return t === 'custom' || t === 'day' ? t : t && isCumulative(t) ? 'cumulative' : 'list';
  });
  protected readonly dated = computed(() => {
    const s = this.sel();
    return s && 'date' in s ? s : null;
  });
  /** Dòng phụ dưới ô ngày: "Lũy kế tháng: 01/12–17/12/2026", "Tuỳ chọn: 30 ngày". */
  protected readonly hint = computed(() => {
    const s = this.sel();
    if (s?.type === 'custom') return `${spanDays(s.from, s.to)} ngày`;
    if (!s || !('date' in s) || !isCumulative(s.type)) return '';
    return `${PERIOD_LABEL[s.type]}: ${dmy(cumulativeStart(s.type, s.date, this.range() ?? undefined))} – ${dmy(s.date)}`;
  });
  protected readonly customError = computed(() => {
    const s = this.sel();
    if (s?.type !== 'custom') return '';
    if (s.from > s.to) return '“Từ ngày” phải trước “Đến ngày”.';
    const max = this.state.maxCustomDays();
    return spanDays(s.from, s.to) > max ? `Tối đa ${max} ngày.` : '';
  });
  /** Lỗi 400 của API cho kỳ đang áp; chỉ hiện khi nháp chưa đổi kỳ. */
  protected readonly apiError = computed(() => {
    const s = this.sel(), applied = this.state.selection();
    if (!s || !applied || JSON.stringify(periodUrl(s)) !== JSON.stringify(periodUrl(applied))) return null;
    const e = this.state.fieldErrors();
    return e['date'] ?? e['from'] ?? e['to'] ?? e['year'] ?? e['index'] ?? null;
  });

  protected readonly showSaved = signal(false);
  protected readonly drag = signal(0);
  private dragFrom: number | null = null;
  private readonly dlg = viewChild.required<ElementRef<HTMLDialogElement>>('dlg');

  constructor() {
    afterNextRender(() => {
      const d = this.dlg().nativeElement;
      if (!d.open) d.showModal();
    });
  }

  protected setType(type: PeriodType): void {
    const r = this.range();
    if (r) this.sel.set(resolvePeriod({ get: k => (k === 'period' ? type : null) }, r));
  }

  protected go(o: { year: number; index: number } | null | undefined): void {
    const s = this.sel();
    if (o && s && 'index' in s) this.sel.set({ type: s.type, year: o.year, index: o.index });
  }

  protected setDate(date: string): void {
    const s = this.dated();
    if (date && s) this.sel.set({ type: s.type, date });
  }

  protected shiftDay(n: number): void {
    const s = this.dated();
    if (s) this.sel.set({ type: s.type, date: addDays(s.date, n) });
  }

  protected setRange(from: string, to: string): void {
    if (from && to) this.sel.set({ type: 'custom', from, to });
  }

  protected apply(): void {
    const s = this.sel();
    const applied = this.state.selection();
    const changed = !applied || JSON.stringify(periodUrl(s!)) !== JSON.stringify(periodUrl(applied)) || this.compare() !== this.state.compare();
    if (s && changed) this.state.apply(s, this.compare());
    this.dlg().nativeElement.close();
  }

  /** Bấm vào nền mờ (chính phần tử dialog, ngoài khung nội dung) thì đóng. */
  protected onDialogClick(e: MouseEvent): void {
    if (e.target === this.dlg().nativeElement) this.dlg().nativeElement.close();
  }

  protected dragStart(e: PointerEvent): void {
    if ((e.target as HTMLElement).closest('button')) return;
    this.dragFrom = e.clientY;
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
  }

  protected dragMove(e: PointerEvent): void {
    if (this.dragFrom !== null) this.drag.set(Math.max(0, e.clientY - this.dragFrom));
  }

  protected dragEnd(): void {
    if (this.dragFrom === null) return;
    this.dragFrom = null;
    if (this.drag() > DRAG_CLOSE) this.dlg().nativeElement.close();
    this.drag.set(0);
  }
}
