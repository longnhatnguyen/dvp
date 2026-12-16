import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { formatParts, formatSignedPercent, formatValue } from '../core/format';
import { KpiValue, Status } from '../core/models';
import { Icon, IconName } from './icon';

const STATUS: Record<Exclude<Status, 'none'>, { label: string; icon: IconName }> = {
  good: { label: 'Đạt mục tiêu', icon: 'good' },
  warning: { label: 'Cần theo dõi', icon: 'warning' },
  critical: { label: 'Chưa đạt', icon: 'critical' },
};

/**
 * Chênh dưới 0,05% thì coi như bằng mục tiêu: không có mũi tên, không tô màu.
 * Phải trùng với KpiRegistry.MetThresholdPct ở API (ngưỡng "Đạt mục tiêu"), nếu không ô KPI sẽ nói hai điều trái nhau.
 */
const MET_THRESHOLD_PCT = 0.05;

function round(v: number, digits: number): number {
  const f = 10 ** digits;
  return Math.round(v * f) / f;
}

interface Comparison {
  label: string;
  text: string;
  tone: 'good' | 'bad' | 'neutral';
  arrow: 'up' | 'down' | null;
}

@Component({
  selector: 'app-kpi-tile',
  imports: [Icon, NgTemplateOutlet, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './kpi-tile.html',
  styleUrl: './kpi-tile.scss',
})
export class KpiTile {
  readonly kpi = input.required<KpiValue>();
  /** Có link → cả ô là liên kết sang tab chi tiết (Tổng quan). */
  readonly link = input<string | null>(null);

  protected readonly showFormula = signal(false);

  protected readonly parts = computed(() => {
    const k = this.kpi();
    return formatParts(k.value, k.format, k.decimals, k.unit);
  });

  protected readonly status = computed(() => {
    const s = this.kpi().status;
    return s === 'none' ? null : { key: s, ...STATUS[s] };
  });

  protected readonly comparisons = computed<Comparison[]>(() => {
    const k = this.kpi();
    const result: Comparison[] = [];
    if (k.target != null && k.value != null)
      result.push(this.compareTo(k, k.target, `${k.targetLabel} ${formatValue(k.target, k.format, k.decimals, k.unit)}`));
    if (k.previous != null && k.value != null) result.push(this.compareTo(k, k.previous, 'Cùng kỳ'));
    return result;
  });

  protected readonly ariaLabel = computed(() => {
    const k = this.kpi();
    const s = this.status();
    return `${k.name}: ${formatValue(k.value, k.format, k.decimals, k.unit)}${s ? ', ' + s.label : ''}`;
  });

  /** Sparkline SVG 12 tháng (polyline thuần, không cần thư viện). */
  protected readonly spark = computed(() => {
    const data = this.kpi().sparkline;
    const points = data.map((v, i) => ({ v, i })).filter((x): x is { v: number; i: number } => x.v != null);
    if (points.length < 2) return null;
    const w = 120, h = 32, pad = 3;
    const min = Math.min(...points.map(x => x.v));
    const max = Math.max(...points.map(x => x.v));
    const span = max - min || 1;
    const xy = points.map(({ v, i }) => [(i / (data.length - 1)) * w, h - pad - ((v - min) / span) * (h - pad * 2)]);
    const line = xy.map(([x, y], i) => `${i ? 'L' : 'M'}${x.toFixed(1)},${y.toFixed(1)}`).join('');
    const last = xy[xy.length - 1];
    return { line, area: `${line}L${last[0].toFixed(1)},${h}L${xy[0][0].toFixed(1)},${h}Z`, last, w, h };
  });

  protected toggleFormula(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.showFormula.update(v => !v);
  }

  private compareTo(k: KpiValue, reference: number, label: string): Comparison {
    // Làm tròn như khi hiển thị: tránh "26,0 vs chỉ tiêu 26,0" mà vẫn ra −0,1%.
    const digits = k.format === 'currency' ? 0 : k.decimals;
    const value = round(k.value!, digits);
    const ref = round(reference, digits);
    const gap = ref === 0 ? 0 : ((value - ref) / Math.abs(ref)) * 100;
    const better = k.direction === 'HigherBetter' ? gap >= 0 : k.direction === 'LowerBetter' ? gap <= 0 : null;
    return {
      label,
      text: formatSignedPercent(gap),
      tone: better === null || Math.abs(gap) < MET_THRESHOLD_PCT ? 'neutral' : better ? 'good' : 'bad',
      arrow: Math.abs(gap) < MET_THRESHOLD_PCT ? null : gap > 0 ? 'up' : 'down',
    };
  }
}
