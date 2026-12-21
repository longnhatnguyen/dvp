import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { AuthService } from '../../core/auth';
import { formatNumber } from '../../core/format';
import { LiveTruckRow, LiveTrucks } from '../../core/models';
import { Icon } from '../../shared/icon';
import { PrintService } from '../../shared/print';
import { TvMode } from '../../core/tv-mode';
import { downloadOpsTable } from './ops-export';
import { TruckFilter, TruckLevel, minutesText, truckCounts, truckLevel, truckMatches, trucksTable } from './ops-rules';

/**
 * Xe trong cảng quá chuẩn (contract v1.19 mục 20.4, `LiveTrucksDto`). Server đã sắp số phút giảm dần và cắt 200 dòng;
 * thẻ hiện 10 dòng đầu, "Xem tất cả" mở hết. Cột biển số chỉ khi `showPlate`. Thiếu chuẩn thời gian thì danh sách là
 * mọi xe trong cảng, tiêu đề phụ ghi rõ.
 */
@Component({
  selector: 'app-trucks-table',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './ops-shared.scss',
  host: { '[class.print-target]': 'printing()' },
  template: `
    <section class="card tt" id="card-opc_now_trucks" tabindex="-1" aria-labelledby="opc_now_trucks-title" [attr.aria-busy]="loading() || null">
      <header class="tt__head">
        <div>
          <h2 class="card__title" id="opc_now_trucks-title">{{ heading() }}</h2>
          @if (!loading()) { <p class="card__subtitle">{{ subtitle() }}</p> }
        </div>
        @if (canExport()) {
          <div class="card__actions">
            <button type="button" class="icon-btn" (click)="download()" [disabled]="loading() || !trucks().rows.length" aria-label="Tải file Excel" title="Tải file Excel">
              <app-icon name="download" />
            </button>
            <button type="button" class="icon-btn" (click)="print.printCard('opc_now_trucks')" [disabled]="loading() || !trucks().rows.length"
              [attr.aria-label]="'In / PDF: ' + heading()" title="In / PDF khối này"><app-icon name="printer" /></button>
          </div>
        }
      </header>

      @if (loading()) {
        <div class="skel-block" style="height: 240px" aria-hidden="true"></div>
        <span class="sr-only">Đang tải số liệu</span>
      } @else if (!trucks().rows.length) {
        <p class="tt__empty">{{ trucks().thresholdMinutes == null ? 'Không có xe nào trong cảng lúc này.' : 'Không có xe nào quá chuẩn lúc này.' }}</p>
      } @else {
        @if (!tv()) {
        <div class="tt__bar">
          <div class="tt__chips" role="group" aria-label="Lọc theo thời gian trong cảng">
            @for (c of chips(); track c.key) {
              <button type="button" class="chip" [class.chip--on]="filter() === c.key" [attr.data-level]="c.level" [attr.aria-pressed]="filter() === c.key"
                (click)="pick(c.key)">{{ c.label }} <b>{{ count(c.n) }}</b></button>
            }
          </div>
          @if (operations().length > 1) {
            <label class="tt__op">Tác nghiệp
              <select [value]="operation()" (change)="pickOp($any($event.target).value)">
                <option value="">Tất cả</option>
                @for (o of operations(); track o) { <option [value]="o">{{ o }}</option> }
              </select>
            </label>
          }
        </div>
        }
        @if (!filtered().length) {
          <p class="tt__empty">Không có xe nào khớp bộ lọc.</p>
        } @else {
          <div class="table-wrap">
            <table class="data-table">
              <thead>
                <tr>
                  <th scope="col" class="num">STT</th>
                  @for (c of table().columns; track c.label; let ci = $index) { @if (keep(ci)) { <th scope="col" [class.num]="c.numeric">{{ c.label }}</th> } }
                </tr>
              </thead>
              <tbody>
                @for (row of shownRows(); track $index; let i = $index) {
                  <tr>
                    <td class="num">{{ i + 1 }}</td>
                    @for (cell of row.cells; track $index; let last = $last; let first = $first; let ci = $index) {
                      @if (!keep(ci)) {
                      } @else if (last) {
                        <td class="num"><span class="dur" [attr.data-level]="row.level">{{ cell.text }}</span></td>
                      } @else if (first && trucks().showPlate) {
                        <td class="plate" translate="no">{{ cell.text }}</td>
                      } @else {
                        <td>{{ cell.text }}</td>
                      }
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (hidden() > 0 && !tv()) {
            <div class="card__foot">
              <button type="button" class="link-btn" (click)="all.set(true)">Xem tất cả {{ count(filtered().length) }} xe<span aria-hidden="true"> →</span></button>
            </div>
          }
        }
        @if (!tv()) { <p class="table-note">{{ legend() }}</p> }
      }
    </section>
  `,
  styles: `
    :host { display: block; }
    .tt__head { display: flex; align-items: flex-start; justify-content: space-between; gap: 8px; margin-bottom: 12px; }
    .tt__head .card__subtitle { margin: 2px 0 0; font-size: 13px; color: var(--text-2); }
    .tt__empty { margin: 4px 0; font-size: 14px; color: var(--text-2); }
    .table-note { margin: 8px 0 0; font-size: 12px; color: var(--text-3); }
    .tt__bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; margin-bottom: 10px; }
    .tt__chips { display: flex; flex-wrap: wrap; gap: 6px; }
    .chip { display: inline-flex; align-items: center; gap: 6px; min-height: 32px; padding: 0 12px; border: 1px solid var(--border); border-radius: 999px;
      background: var(--surface); color: var(--text-2); font: inherit; font-size: 13px; cursor: pointer; transition: background-color .15s, border-color .15s; }
    .chip b { color: var(--text-1); font-variant-numeric: tabular-nums; }
    .chip:hover { border-color: var(--text-3); }
    .chip:focus-visible { outline: 2px solid var(--brand-accent); outline-offset: 2px; }
    .chip--on { background: var(--text-1); border-color: var(--text-1); color: var(--surface); }
    .chip--on b { color: var(--surface); }
    .chip[data-level='over']:not(.chip--on) b { color: var(--warning-text); }
    .chip[data-level='long']:not(.chip--on) b, .chip[data-level='day']:not(.chip--on) b { color: var(--critical-text); }
    .tt__op { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; color: var(--text-2); }
    .tt__op select { min-height: 32px; padding: 0 8px; border: 1px solid var(--border); border-radius: 6px; background: var(--surface); color: var(--text-1); font: inherit; }
    .plate { font-family: ui-monospace, 'SFMono-Regular', Consolas, monospace; font-weight: 700; letter-spacing: .02em; white-space: nowrap; }
    .dur { display: inline-block; padding: 2px 8px; border-radius: 4px; font-weight: 600; white-space: nowrap; font-variant-numeric: tabular-nums; }
    .dur[data-level='ok'] { color: var(--text-1); }
    .dur[data-level='over'] { background: var(--warning-soft); color: var(--warning-text); }
    .dur[data-level='long'] { background: var(--critical-soft); color: var(--critical-text); }
    .dur[data-level='day'] { background: var(--critical-text); color: var(--surface); }
  `,
})
export class TrucksTable {
  readonly trucks = input.required<LiveTrucks>();
  readonly canExport = input(false);
  readonly loading = input(false);
  readonly source = input('');

  protected readonly print = inject(PrintService);
  private readonly auth = inject(AuthService);
  protected readonly printing = computed(() => this.print.cardId() === 'opc_now_trucks');

  readonly asOf = input<string | null>(null);

  /** Lọc nhanh theo mốc thời gian và theo tác nghiệp; đổi lọc thì thu lại 10 dòng. */
  protected readonly filter = signal<TruckFilter>('all');
  protected readonly operation = signal('');
  protected readonly all = signal(false);

  private readonly counts = computed(() => truckCounts(this.trucks()));
  protected readonly chips = computed(() => {
    const c = this.counts();
    const t = this.trucks().thresholdMinutes;
    const list: { key: TruckFilter; label: string; n: number; level: TruckLevel | null }[] = [{ key: 'all', label: 'Tất cả', n: this.trucks().total, level: null }];
    if (t != null) list.push({ key: 'over', label: 'Quá chuẩn', n: c.over, level: 'over' });
    list.push({ key: 'long', label: 'Quá 2 giờ', n: c.long, level: 'long' }, { key: 'day', label: 'Quá 24 giờ', n: c.day, level: 'day' });
    return list;
  });
  protected readonly operations = computed(() => [...new Set(this.trucks().rows.map(r => r.operation).filter(Boolean))].sort());

  /** Bảng xuất Excel/in giữ đủ danh sách; bảng trên màn theo bộ lọc. */
  protected readonly table = computed(() => trucksTable(this.trucks(), this.asOf()));
  protected readonly filtered = computed(() => {
    const t = this.trucks(), f = this.tv() ? 'all' : this.filter(), op = this.tv() ? '' : this.operation(), rows = this.table().rows;
    const out: { cells: (typeof rows)[number]; level: TruckLevel }[] = [];
    t.rows.forEach((r: LiveTruckRow, i) => {
      if (truckMatches(r.minutes, t.thresholdMinutes, f) && (!op || r.operation === op)) out.push({ cells: rows[i], level: truckLevel(r.minutes, t.thresholdMinutes) });
    });
    return out;
  });
  /** Chế độ TV: 6 xe ở lâu nhất, không lọc, không phân trang. */
  protected readonly tv = inject(TvMode).on;
  protected readonly shownRows = computed(() =>
    this.tv() ? this.filtered().slice(0, 6) : this.all() || this.printing() ? this.filtered() : this.filtered().slice(0, 10));
  protected readonly hidden = computed(() => this.filtered().length - this.shownRows().length);

  protected readonly heading = computed(() => {
    const t = this.trucks();
    return t.thresholdMinutes == null ? 'Xe đang trong cảng' : `Xe trong cảng quá ${minutesText(t.thresholdMinutes)}`;
  });
  protected readonly subtitle = computed(() => {
    const t = this.trucks();
    const base = `${this.count(t.total)} xe, ở lâu nhất trước`;
    return t.thresholdMinutes == null ? `${base} · chưa nhập chuẩn thời gian` : base;
  });
  protected readonly legend = computed(() => {
    const t = this.trucks();
    const scope = t.total > t.rows.length ? `Số đếm trên ${this.count(t.rows.length)} xe ở lâu nhất. ` : '';
    const colors = t.thresholdMinutes == null ? 'Tô màu: đỏ quá 2 giờ, đỏ đậm quá 24 giờ (chưa có chuẩn nên không tô mức quá chuẩn).'
      : `Tô màu: vàng quá chuẩn ${minutesText(t.thresholdMinutes)}, đỏ quá 2 giờ, đỏ đậm quá 24 giờ.`;
    return scope + colors;
  });

  /** Chế độ TV: bỏ cột Số container, Vị trí, Thiết bị để bảng hẹp vừa cột phải của màn. */
  private static readonly TV_HIDDEN = new Set(['Số container', 'Vị trí', 'Thiết bị']);
  protected keep(i: number): boolean {
    return !this.tv() || !TrucksTable.TV_HIDDEN.has(this.table().columns[i]?.label ?? '');
  }

  protected pick(f: TruckFilter): void {
    this.filter.set(f);
    this.all.set(false);
  }

  protected pickOp(op: string): void {
    this.operation.set(op);
    this.all.set(false);
  }

  protected count(n: number): string {
    return formatNumber(n);
  }

  protected download(): void {
    if (!this.canExport()) return;
    downloadOpsTable(this.table(), this.heading(), this.auth.me(), this.source());
  }
}
