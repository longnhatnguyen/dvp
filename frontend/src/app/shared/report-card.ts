import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { formatNumber, formatValue } from '../core/format';
import { CompareMode, Report } from '../core/models';
import { ThemeService } from '../core/theme';
import { buildChartOption } from './chart-options';
import { Echart } from './echart';
import { Icon } from './icon';
import { buildTable, toCsv } from './report-table';

@Component({
  selector: 'app-report-card',
  imports: [Echart, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './report-card.html',
  styleUrl: './report-card.scss',
  host: { '[class.wide]': 'wide()' },
})
export class ReportCard {
  readonly report = input.required<Report>();
  readonly compare = input<CompareMode>('plan');
  /** Công thức của KPI gắn với báo cáo (nếu có) — hiện khi bấm ⓘ. */
  readonly formula = input<string | null>(null);
  readonly wide = input(false);
  /** Tên phòng khi số liệu của thẻ chỉ tính trên một phòng (contract mục 8, `scope`). */
  readonly scope = input<string | null>(null);

  private readonly theme = inject(ThemeService);

  protected readonly view = signal<'chart' | 'table'>('chart');
  protected readonly showInfo = signal(false);

  protected readonly isEmpty = computed(() => {
    const r = this.report();
    if (r.kind === 'segments') return !(r.groups ?? []).some(g => g.parts.some(p => p.value > 0));
    if (r.kind === 'calendar') return (r.calendar ?? []).length === 0;
    return !r.series.some(s => s.data.some(v => v != null));
  });

  protected readonly option = computed(() => buildChartOption(this.report(), this.theme.palette(), this.compare()));
  protected readonly table = computed(() => buildTable(this.report(), this.compare()));

  protected readonly chartHeight = computed(() => {
    const r = this.report();
    if (r.kind === 'hbar') return Math.max(160, r.categories.length * 38 + (r.thresholds?.length ? 40 : 16));
    if (r.kind === 'calendar') return (r.calendar?.length ?? 0) > 100 ? 200 : 300;
    if (r.kind === 'waterfall') return r.categories.length * 36 + 32;
    return 280;
  });

  protected readonly tableHeight = computed(() => Math.max(this.chartHeight(), 280));

  /** Thanh tỷ trọng cho báo cáo dạng "segments" — vẽ bằng HTML, nhãn ghi trực tiếp. */
  protected readonly segments = computed(() =>
    (this.report().groups ?? []).map(g => {
      const total = g.parts.reduce((s, p) => s + p.value, 0);
      return {
        label: g.label,
        total: formatValue(total, 'number', 0, g.unit),
        parts: g.parts.map((p, i) => {
          const share = total ? (p.value / total) * 100 : 0;
          return { name: p.name, share, shareText: `${formatNumber(share, 1)}%`, value: formatValue(p.value, 'number', 0, g.unit), slot: i + 1 };
        }),
      };
    }),
  );

  protected download(): void {
    const blob = new Blob([toCsv(this.table())], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${this.report().id}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }
}
