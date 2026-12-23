import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { AuthService } from '../../core/auth';
import { formatNumber } from '../../core/format';
import { REPORT_HELP } from '../../core/report-help';
import { Icon } from '../../shared/icon';
import { LiveTrucks } from '../../core/models';
import { MenuItem, RowMenu } from '../admin/row-menu';
import { PrintService } from '../../shared/print';
import { TvMode } from '../../core/tv-mode';
import { downloadOpsTable } from './ops-export';
import {
  TruckFilter, TruckLevel, containerText, minutesText, operationName, plateText, timeInText, truckLevel,
  truckMatches, trucksTable,
} from './ops-rules';

/**
 * Xe trong cảng quá chuẩn (contract v1.19 mục 20.4, `LiveTrucksDto`). Server đã sắp số phút giảm dần, cắt 200 dòng mỗi nhóm (dưới / từ 1 ngày);
 * thẻ hiện 10 dòng đầu, "Xem thêm" mở hết. Cột biển số chỉ khi `showPlate`. Thiếu chuẩn thời gian thì danh sách là
 * mọi xe trong cảng, tiêu đề phụ ghi rõ.
 */
@Component({
  selector: 'app-trucks-table',
  imports: [Icon, RowMenu],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './ops-shared.scss',
  host: { '[class.print-target]': 'printing()' },
  template: `
    <section class="card tt" id="card-opc_now_trucks" tabindex="-1" aria-labelledby="opc_now_trucks-title" [attr.aria-busy]="loading() || null">
      <header class="tt__head">
        <div class="card__titlerow">
          <h2 class="card__title" id="opc_now_trucks-title"><app-icon class="card__icon" name="list" [size]="16" />{{ heading() }}</h2>
          <button type="button" class="card__tip no-print" [attr.aria-expanded]="info()" [attr.aria-label]="'Cách tính: ' + heading()"
            title="Cách tính" (click)="info.set(!info())"><app-icon name="info" [size]="15" /></button>
        </div>
        @if (canExport() && !loading() && trucks().rows.length) {
          <div class="card__actions"><app-row-menu [label]="'Thao tác: ' + heading()" [items]="menu" (select)="onMenu($event)" /></div>
        }
      </header>
      @if (info()) { <p class="card__help no-print">{{ help['opc_now_trucks'] }}</p> }

      @if (loading()) {
        <div class="skel-block" style="height: 240px" aria-hidden="true"></div>
        <span class="sr-only">Đang tải số liệu</span>
      } @else if (!trucks().rows.length) {
        <p class="tt__empty">{{ trucks().thresholdMinutes == null ? 'Không có xe nào trong cảng lúc này.' : 'Không có xe nào ở quá ' + minutes() + ' lúc này.' }}</p>
      } @else {
        @if (!tv()) {
        <div class="tt__bar">
          <p class="tt__note">@if (trucks().rows.length < trucks().total) {Danh sách gồm {{ count(trucks().rows.length) }} trong {{ count(trucks().total) }} xe{{ over() }}.} @else if (over()) {{{ count(trucks().total) }} xe{{ over() }}.}</p>
          <label class="tt__op select">Thời gian
            <select (change)="pick($any($event.target).value)">
              @for (f of filters; track f.key) { <option [value]="f.key" [selected]="filter() === f.key">{{ f.label }}</option> }
            </select>
          </label>
          @if (operations().length > 1) {
            <label class="tt__op select">Tác nghiệp
              <select (change)="pickOp($any($event.target).value)">
                <option value="" [selected]="!activeOperation()">Tất cả</option>
                @for (o of operations(); track o) { <option [value]="o" [selected]="activeOperation() === o">{{ name(o) }}</option> }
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
                  @if (trucks().showPlate) { <th scope="col">Biển số</th> }
                  <th scope="col">Tác nghiệp</th>
                  @if (!tv()) { <th scope="col">Container</th><th scope="col">Vị trí · thiết bị</th> }
                  <th scope="col">Vào cổng</th>
                  <th scope="col" class="num">Đã ở trong cảng</th>
                </tr>
              </thead>
              <tbody>
                @for (r of shownRows(); track $index) {
                  <tr>
                    @if (trucks().showPlate) { <td class="tt__plate" translate="no">{{ plate(r.truckNo) }}</td> }
                    <td>{{ name(r.operation) }}@if (r.operation && name(r.operation) !== r.operation) {<span class="tt__sub" translate="no"> {{ r.operation }}</span>}</td>
                    @if (!tv()) {
                      <td class="tt__cntr" translate="no">{{ cntr(r.cntrNo) }}</td>
                      <td>{{ r.location || '—' }}@if (r.equipment) {<span class="tt__sub"> · {{ r.equipment }}</span>}</td>
                    }
                    <td>{{ timeIn(r.timeIn) }}</td>
                    <td class="num"><span class="dur" [attr.data-level]="level(r.minutes)">{{ duration(r.minutes) }}</span></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (hidden() > 0 && !tv()) {
            <div class="card__foot">
              <button type="button" class="link-btn" (click)="all.set(true)">Xem thêm {{ count(hidden()) }} xe<span aria-hidden="true"> →</span></button>
            </div>
          }
        }
      }
    </section>
  `,
  styles: `
    :host { display: block; }
    .tt__head { display: flex; align-items: flex-start; justify-content: space-between; gap: 8px; margin-bottom: 12px; }
    .tt__empty { margin: 4px 0; font-size: 14px; color: var(--text-2); }
    .tt__bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: flex-end; gap: 8px 16px; margin-bottom: 10px; }
    .tt__note { margin: 0 auto 0 0; font-size: 13px; color: var(--text-2); }
    .tt__op { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; color: var(--text-2); }
    .data-table tbody tr:hover td { background: var(--surface-2); }
    .data-table td { font-variant-numeric: tabular-nums; white-space: nowrap; }
    .tt__plate { font-weight: 700; color: var(--text-1); }
    .tt__cntr { letter-spacing: .02em; }
    .tt__sub { font-size: 12px; color: var(--text-3); }
    .dur { font-weight: 600; }
    .dur[data-level='long'] { color: var(--warning-text); }
    .dur[data-level='day'] { color: var(--critical-text); }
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

  /** Lọc theo thời gian trong cảng và theo tác nghiệp; đổi lọc thì thu lại 10 dòng. */
  protected readonly filter = signal<TruckFilter>('all');
  protected readonly operation = signal('');
  protected readonly info = signal(false);
  protected readonly help = REPORT_HELP;
  protected readonly all = signal(false);
  protected readonly filters: readonly { key: TruckFilter; label: string }[] = [
    { key: 'all', label: 'Tất cả' }, { key: 'short', label: 'Đến 2 giờ' }, { key: 'long', label: '2 – 24 giờ' }, { key: 'day', label: 'Từ 1 ngày' },
  ];
  protected readonly operations = computed(() => [...new Set(this.trucks().rows.map(r => r.operation).filter(Boolean))].sort());

  /** Tác nghiệp đang lọc thật sự: tải lại mà mã đã chọn không còn (hoặc ô chọn bị ẩn) thì coi như "Tất cả". */
  protected readonly activeOperation = computed(() => {
    const ops = this.operations(), op = this.operation();
    return ops.length > 1 && ops.includes(op) ? op : '';
  });
  /** File Excel giữ đủ danh sách server trả; bảng trên màn theo bộ lọc. */
  protected readonly table = computed(() => trucksTable(this.trucks(), this.asOf()));
  protected readonly filtered = computed(() => {
    const f = this.tv() ? 'all' : this.filter(), op = this.tv() ? '' : this.activeOperation();
    return this.trucks().rows.filter(r => truckMatches(r.minutes, f) && (!op || r.operation === op));
  });
  /** Chế độ TV: 6 xe ở lâu nhất, không lọc, không phân trang. */
  protected readonly tv = inject(TvMode).on;
  protected readonly shownRows = computed(() =>
    this.tv() ? this.filtered().slice(0, 6) : this.all() || this.printing() ? this.filtered() : this.filtered().slice(0, 10));
  protected readonly hidden = computed(() => this.filtered().length - this.shownRows().length);

  protected readonly heading = computed(() => 'Thống kê xe ở trong cảng');
  protected readonly minutes = computed(() => minutesText(this.trucks().thresholdMinutes ?? 0));
  /** Có chuẩn thời gian thì danh sách và tổng chỉ gồm xe quá chuẩn: phải nói rõ. */
  protected readonly over = computed(() => (this.trucks().thresholdMinutes == null ? '' : ` ở quá ${this.minutes()}`));

  protected pick(f: TruckFilter): void {
    this.filter.set(f);
    this.all.set(false);
  }

  protected readonly name = operationName;
  protected readonly plate = plateText;
  protected readonly cntr = containerText;
  protected readonly duration = minutesText;
  protected timeIn(iso: string | null): string {
    return timeInText(iso, this.asOf());
  }
  protected level(minutes: number): TruckLevel {
    return truckLevel(minutes, this.trucks().thresholdMinutes);
  }

  protected pickOp(op: string): void {
    this.operation.set(op);
    this.all.set(false);
  }

  protected count(n: number): string {
    return formatNumber(n);
  }

  protected readonly menu: MenuItem[] = [{ id: 'download', label: 'Tải file Excel', icon: 'download' }, { id: 'print', label: 'In / PDF', icon: 'printer' }];

  protected onMenu(id: string): void {
    if (id === 'download') this.download();
    else if (this.canExport()) this.print.printCard('opc_now_trucks');
  }

  protected download(): void {
    if (!this.canExport()) return;
    downloadOpsTable(this.table(), this.heading(), this.auth.me(), this.source());
  }
}
