import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DashboardState, PeriodOption } from '../core/dashboard-state';
import { addDays, cumulativeStart, dmy, isCumulative, isDated } from '../core/period-rules';
import { DateInput } from '../shared/date-input';
import { Icon } from '../shared/icon';

/**
 * Ô giá trị của kỳ theo kiểu đang chọn (contract v1.8 mục 15.1):
 * tháng, quý, năm, tuần: ô chọn kèm nút kỳ trước/sau; ngày: ô ngày kèm nút ngày trước/sau;
 * lũy kế tháng, quý, năm: "01/12 đến" + ô ngày; tuỳ chọn: từ ngày – đến ngày. Lỗi 400 theo trường của API hiện ngay dưới ô.
 */
@Component({
  selector: 'app-period-picker',
  imports: [Icon, DateInput],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let sel = state.selection();
    @let r = state.range();
    @let err = state.fieldErrors();
    <div class="pp">
      @switch (sel && isCumulative(sel.type) ? 'cumulative' : sel?.type) {
        @case ('day') {
          @if (dated(); as sel) {
            <div class="pp__step">
              <button type="button" class="icon-btn pp__nav" [disabled]="!r || sel.date <= r.dataStart" (click)="shiftDay(-1)" aria-label="Ngày trước">
                <app-icon name="chevronLeft" />
              </button>
              <app-date-input class="pp__date" inputId="pp-date" [value]="sel.date" [min]="r?.dataStart ?? ''" [max]="r?.dataEnd ?? ''"
                [invalid]="!!err['date']" [describedBy]="err['date'] ? 'pp-err' : ''" (valueChange)="setDate($event)" />
              <button type="button" class="icon-btn pp__nav" [disabled]="!r || sel.date >= r.dataEnd" (click)="shiftDay(1)" aria-label="Ngày sau">
                <app-icon name="chevron" />
              </button>
            </div>
          }
        }
        @case ('cumulative') {
          @if (dated(); as sel) {
            <label class="pp__lbl" for="pp-date">{{ cumulativeFrom() }} đến</label>
            <app-date-input class="pp__date" inputId="pp-date" [value]="sel.date" [min]="r?.dataStart ?? ''" [max]="r?.dataEnd ?? ''"
              [invalid]="!!err['date']" [describedBy]="err['date'] ? 'pp-err' : ''" (valueChange)="setDate($event)" />
          }
        }
        @case ('custom') {
          @if (range(); as sel) {
            <label class="sr-only" for="pp-from">Từ ngày</label>
            <app-date-input class="pp__date" inputId="pp-from" [value]="sel.from" [min]="r?.dataStart ?? ''" [max]="sel.to"
              [invalid]="!!err['from']" [describedBy]="err['from'] ? 'pp-err' : ''" (valueChange)="setRange($event, sel.to)" />
            <span class="pp__dash" aria-hidden="true">–</span>
            <label class="sr-only" for="pp-to">Đến ngày</label>
            <app-date-input class="pp__date" inputId="pp-to" [value]="sel.to" [min]="sel.from" [max]="r?.dataEnd ?? ''"
              [invalid]="!!err['to']" [describedBy]="err['to'] ? 'pp-err' : ''" (valueChange)="setRange(sel.from, $event)" />
          }
        }
        @default {
          <div class="pp__step">
            <button type="button" class="icon-btn pp__nav" [disabled]="!older()" (click)="go(older())"
              [attr.aria-label]="older() ? 'Kỳ trước: ' + older()!.label : 'Không có kỳ trước'" [attr.title]="older()?.label ?? null">
              <app-icon name="chevronLeft" />
            </button>
            <label class="select pp__select" [class.select--compact]="compact()">
              <span class="sr-only">Kỳ báo cáo</span>
              <select [value]="state.selected()?.value ?? ''" (change)="state.setPeriod($any($event.target).value)"
                [disabled]="state.options().length === 0" [attr.aria-invalid]="err['year'] || err['index'] ? true : null">
                @for (g of groups(); track g.year) {
                  @if (g.year) {
                    <optgroup [label]="g.year">
                      @for (o of g.options; track o.value) {
                        <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ compact() ? o.short : o.label }}</option>
                      }
                    </optgroup>
                  } @else {
                    @for (o of g.options; track o.value) {
                      <option [value]="o.value" [selected]="o.value === state.selected()?.value">{{ compact() ? o.short : o.label }}</option>
                    }
                  }
                }
              </select>
            </label>
            <button type="button" class="icon-btn pp__nav" [disabled]="!newer()" (click)="go(newer())"
              [attr.aria-label]="newer() ? 'Kỳ sau: ' + newer()!.label : 'Không có kỳ sau'" [attr.title]="newer()?.label ?? null">
              <app-icon name="chevron" />
            </button>
          </div>
        }
      }
    </div>
    @if (error(); as e) { <p class="pp__err" id="pp-err" role="alert"><app-icon name="critical" [size]="14" />{{ e }}</p> }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: 4px; min-width: 0; position: relative; }
    .pp, .pp__step { display: flex; align-items: center; gap: 4px; min-width: 0; }
    .pp__date { width: 164px; }
    .pp__lbl, .pp__dash { font-size: 13px; color: var(--text-2); white-space: nowrap; }
    .pp__err {
      position: absolute; top: 100%; left: 0; z-index: 1; margin: 2px 0 0; padding: 4px 8px; display: flex; gap: 6px; align-items: center;
      max-width: 360px; border-radius: 6px; background: var(--surface); box-shadow: 0 2px 8px rgba(0, 0, 0, 0.12);
      font-size: 12px; font-weight: 500; color: var(--critical-text);
    }
    @media (pointer: coarse) { .pp__nav { width: 44px; height: 44px; } }
    @media (max-width: 600px) {
      :host, .pp, .pp__step, .pp__select { flex: 1; }
      .pp__select select { width: 100%; }
      .pp__date { width: auto; flex: 1; min-width: 118px; }
    }
  `,
})
export class PeriodPicker {
  /** Màn hẹp: nhãn kỳ ngắn ("11/26", "Q4/26", "Tuần 51/26"). */
  readonly compact = input(false);

  protected readonly state = inject(DashboardState);

  /** Lỗi 400 của kỳ (contract 15.1), một dòng. */
  protected readonly error = computed(() => {
    const e = this.state.fieldErrors();
    return e['date'] ?? e['from'] ?? e['to'] ?? e['year'] ?? e['index'] ?? e['periodType'] ?? e['compare'] ?? null;
  });

  protected readonly isCumulative = isCumulative;

  /** Kỳ theo ngày (ngày, lũy kế) và kỳ tuỳ chọn, đã thu hẹp kiểu cho template. */
  protected readonly dated = computed(() => {
    const sel = this.state.selection();
    return sel && 'date' in sel ? sel : null;
  });
  /** Ngày đầu kỳ lũy kế, "01/12" (lũy kế tháng), "01/10" (quý), "01/01" (năm); cắt ở ngày đầu có dữ liệu. */
  protected readonly cumulativeFrom = computed(() => {
    const sel = this.dated();
    const range = this.state.range();
    return sel && isCumulative(sel.type) ? dmy(cumulativeStart(sel.type, sel.date, range ?? undefined)).slice(0, 5) : '';
  });
  protected readonly range = computed(() => {
    const sel = this.state.selection();
    return sel?.type === 'custom' ? sel : null;
  });

  private readonly index = computed(() => {
    const value = this.state.selected()?.value;
    return this.state.options().findIndex(o => o.value === value);
  });
  protected readonly older = computed<PeriodOption | null>(() => {
    const i = this.index();
    return i < 0 ? null : (this.state.options()[i + 1] ?? null);
  });
  protected readonly newer = computed<PeriodOption | null>(() => {
    const i = this.index();
    return i <= 0 ? null : (this.state.options()[i - 1] ?? null);
  });

  /** Nhóm theo năm (tháng, quý, tuần); kiểu năm thì không nhóm. */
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

  protected setDate(date: string): void {
    const type = this.state.periodType();
    if (date && isDated(type)) this.state.setSelection({ type, date });
  }

  protected shiftDay(n: number): void {
    const sel = this.state.selection();
    if (sel?.type === 'day') this.state.setSelection({ type: 'day', date: addDays(sel.date, n) });
  }

  protected setRange(from: string, to: string): void {
    if (from && to) this.state.setSelection({ type: 'custom', from, to });
  }
}
