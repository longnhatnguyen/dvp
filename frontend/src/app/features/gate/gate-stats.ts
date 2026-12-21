import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ThemeService } from '../../core/theme';
import { ChartOption, Echart } from '../../shared/echart';
import { Icon } from '../../shared/icon';
import { DateInput } from '../../shared/date-input';
import { loadError } from '../admin/admin-api';
import { addDays, displayDay, spanDays, vnDay } from '../admin/audit-time';
import { GateApi, GateStats } from './gate-api';
import { formatStay } from './gate-rules';

const MAX_DAYS = 366;
const FONT = 'Inter Variable, system-ui, "Segoe UI", sans-serif';

/** Khối "Thống kê" (`gate.gt_stats.view`): 5 chỉ tiêu và cột vào/ra theo ngày. */
@Component({
  selector: 'app-gate-stats',
  imports: [Echart, Icon, DateInput],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss', './gate.scss'],
  template: `
    <section class="card" aria-labelledby="gt-title" [attr.aria-busy]="res.isLoading()">
      <div class="card-head">
        <h2 id="gt-title" class="card-title">Thống kê</h2>
        <div class="filters filters--inline">
          <div class="field"><label for="gt-from">Từ ngày</label>
            <app-date-input inputId="gt-from" [value]="from()" [max]="to()" (valueChange)="from.set($event)" [invalid]="!!rangeError()" /></div>
          <div class="field"><label for="gt-to">Đến ngày</label>
            <app-date-input inputId="gt-to" [value]="to()" [min]="from()" (valueChange)="to.set($event)" [invalid]="!!rangeError()" /></div>
        </div>
      </div>
      @if (rangeError(); as e) {
        <p class="field__error" role="alert">{{ e }}</p>
      } @else if (!stats() && failure(); as f) {
        <div class="alert" role="alert"><app-icon [name]="f.forbidden ? 'lock' : 'critical'" [size]="18" /><p>{{ f.message }}</p>
          @if (f.retry) { <button type="button" class="btn" (click)="res.reload()">Thử lại</button> }</div>
      } @else if (!stats()) {
        <div class="stats">@for (i of [1, 2, 3, 4, 5]; track i) { <div class="skel stat-skel"></div> }</div>
        <div class="skel chart-skel"></div>
      } @else {
        @let s = stats()!;
        @if (res.error()) { <p class="alert" role="alert"><app-icon name="critical" [size]="16" />Không cập nhật được. Đang hiện số liệu trước đó.</p> }
        <dl class="stats">
          <div class="stat"><dt>Lượt vào</dt><dd>{{ fmt(s.totalIn) }}</dd></div>
          <div class="stat"><dt>Lượt ra</dt><dd>{{ fmt(s.totalOut) }}</dd></div>
          <div class="stat"><dt>Số người</dt><dd>{{ fmt(s.people) }}</dd></div>
          <div class="stat"><dt>Đang ở trong</dt><dd>{{ fmt(s.insideNow) }}</dd></div>
          <div class="stat"><dt>Ở lại trung bình</dt><dd>{{ stay() }}</dd></div>
        </dl>
        @if (s.totalIn + s.totalOut === 0) {
          <p class="empty">Không có lượt vào ra nào từ {{ displayDay(s.from) }} đến {{ displayDay(s.to) }}.</p>
        } @else {
          <div class="chart" [appEchart]="option()" role="img" [attr.aria-label]="'Lượt vào và ra theo ngày, từ ' + displayDay(s.from) + ' đến ' + displayDay(s.to)"></div>
        }
      }
    </section>
  `,
})
export class GateStatsCard {
  private readonly api = inject(GateApi);
  private readonly theme = inject(ThemeService);
  protected readonly displayDay = displayDay;
  protected readonly fmt = (n: number) => n.toLocaleString('vi-VN');

  private readonly today = vnDay();
  protected readonly from = signal(addDays(this.today, -29));
  protected readonly to = signal(this.today);
  protected readonly rangeError = computed(() => {
    if (!this.from() || !this.to()) return 'Chọn đủ hai ngày.';
    if (this.from() > this.to()) return 'Ngày bắt đầu phải trước hoặc trùng ngày kết thúc.';
    if (spanDays(this.from(), this.to()) > MAX_DAYS) return `Khoảng ngày tối đa ${MAX_DAYS} ngày.`;
    return null;
  });
  protected readonly res = this.api.statsResource(() => (this.rangeError() ? undefined : { from: this.from(), to: this.to() }));
  protected readonly stats = computed<GateStats | null>(() => (this.res.hasValue() ? this.res.value() : null));
  protected readonly failure = computed(() => (this.res.error() ? loadError(this.res.error()) : null));
  protected readonly stay = computed(() => formatStay(this.stats()?.avgStayMinutes ?? null));

  protected readonly option = computed<ChartOption>(() => {
    const p = this.theme.palette();
    const days = this.stats()?.byDay ?? [];
    const axisText = { color: p.inkMuted, fontFamily: FONT, fontSize: 12 };
    const bar = (name: string, color: string, key: 'in' | 'out') => ({
      name, type: 'bar', barMaxWidth: 18, barGap: '12%', data: days.map(d => d[key]),
      itemStyle: { color, borderRadius: [4, 4, 0, 0] },
      emphasis: { focus: 'series' },
    });
    return {
      animation: false,
      textStyle: { fontFamily: FONT },
      grid: { left: 8, right: 8, top: 36, bottom: 4, containLabel: true },
      legend: { top: 0, left: 0, icon: 'roundRect', itemWidth: 12, itemHeight: 12, textStyle: { color: p.ink, fontFamily: FONT } },
      tooltip: { trigger: 'axis', axisPointer: { type: 'shadow' }, backgroundColor: p.surface, borderColor: p.grid, textStyle: { color: p.ink, fontFamily: FONT } },
      xAxis: { type: 'category', data: days.map(d => displayDay(d.date).slice(0, 5)), axisLine: { lineStyle: { color: p.axis } }, axisTick: { show: false }, axisLabel: axisText },
      yAxis: { type: 'value', minInterval: 1, splitLine: { lineStyle: { color: p.grid } }, axisLabel: axisText },
      series: [bar('Vào', p.series[0], 'in'), bar('Ra', p.series[1], 'out')],
    };
  });
}
