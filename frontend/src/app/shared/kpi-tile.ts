import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { formatParts, formatValue, kpiComparisons } from '../core/format';
import { KpiValue } from '../core/models';
import { Icon, IconName } from './icon';
import { sparkPath } from './kpi-spark';
import { trendLevel, trendTone } from './kpi-trend';

type StatusKey = 'good' | 'warning' | 'critical';

/** Nhãn trạng thái của KPI có ngưỡng cố định (contract v1.6: `empty_ratio`, `berth_occupancy`). */
const STATUS: Record<StatusKey, { label: string; icon: IconName }> = {
  good: { label: 'Trong ngưỡng', icon: 'check' },
  warning: { label: 'Cần theo dõi', icon: 'warning' },
  critical: { label: 'Vượt ngưỡng', icon: 'critical' },
};

/** Nối số với đơn vị bằng khoảng trắng không ngắt: "27,5 tỷ" không bị tách khi dòng phải xuống. */
function keepUnit(s: string): string {
  return s.replace(/(\d) (?=\S)/g, '$1\u00a0');
}

interface LineView {
  kind: 'plan' | 'yoy';
  label: string;
  reference: string;
  delta: string;
  /** Màu theo `status` của API: chỉ dòng so ngưỡng mới có màu; dòng cùng kỳ luôn trung tính. */
  tone: StatusKey | 'neutral';
}

/**
 * Ô KPI theo mẫu `kpi-tiles.png`: viền trái và huy hiệu theo `status` của API, số lớn kèm đơn vị, các dòng so sánh,
 * sparkline có nhãn kỳ đang xem. `status = "none"` (KPI không có ngưỡng) là trung tính: không viền màu, huy hiệu xám
 * ghi % so cùng kỳ, không tô xanh đỏ theo chênh lệch.
 */
@Component({
  selector: 'app-kpi-tile',
  imports: [Icon, NgTemplateOutlet, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './kpi-tile.html',
  styleUrl: './kpi-tile.scss',
})
export class KpiTile {
  readonly kpi = input.required<KpiValue>();
  /** Có link → cả ô là liên kết sang màn chi tiết (Tổng quan). */
  readonly link = input<string | null>(null);
  /** Tên phòng khi số chỉ tính trên một phòng (contract mục 8, `scope`). */
  readonly scope = input<string | null>(null);
  /** Đang tải số của kỳ mới: giữ khung ô, thay phần số bằng khung xương. */
  readonly loading = input(false);

  protected readonly showFormula = signal(false);

  protected readonly parts = computed(() => {
    const k = this.kpi();
    return formatParts(k.value, k.format, k.decimals, k.unit);
  });

  protected readonly scopeName = computed(() => (this.kpi().tab === 'workforce' ? this.scope() : null));

  protected readonly status = computed<StatusKey | null>(() => {
    const s = this.kpi().status;
    return s === 'good' || s === 'warning' || s === 'critical' ? s : null;
  });
  protected readonly statusView = computed(() => {
    const s = this.status();
    return s ? STATUS[s] : null;
  });

  /**
   * Huy hiệu của KPI không có ngưỡng: % so cùng kỳ, mũi tên chỉ chiều. Màu theo `direction` (xem `trendTone`),
   * càng chênh nhiều so với cùng kỳ thì càng đậm (4 bậc, `trendLevel`).
   */
  protected readonly yoyBadge = computed(() => {
    const k = this.kpi();
    if (this.status() || k.value == null) return null;
    const line = kpiComparisons(k).find(l => l.kind === 'yoy');
    if (!line || line.gap.sign === 0) return null;
    const text = k.format === 'percent' ? line.gap.abs : line.gap.pct;
    if (!text) return null;
    const up = line.gap.sign > 0;
    const level = k.previous == null ? 1 : trendLevel(k.value, k.previous, k.format === 'percent');
    return { up, text: keepUnit(text), cls: `badge badge--trend badge--trend-${trendTone(k.direction, up)} badge--l${level}` };
  });

  protected readonly lines = computed<LineView[]>(() => {
    const k = this.kpi();
    const st = this.status();
    return kpiComparisons(k).map(c => ({
      kind: c.kind,
      label: c.kind === 'yoy' ? 'Cùng kỳ' : c.label,
      reference: keepUnit(c.reference),
      delta: keepUnit(c.gap.text),
      tone: c.kind === 'plan' && st ? st : 'neutral',
    }));
  });

  protected readonly ariaLabel = computed(() => {
    const k = this.kpi();
    const scope = this.scopeName();
    const head = `${k.name}${scope ? ' · ' + scope : ''}: ${k.value == null ? 'chưa có số liệu' : formatValue(k.value, k.format, k.decimals, k.unit)}`;
    const lines = this.lines().map(l => `${l.label} ${l.reference}, chênh ${l.delta}`);
    return [head, this.statusView()?.label ?? null, ...lines].filter(Boolean).join('. ');
  });

  /** Sparkline 12 tháng: đứt nét ở tháng không có số (không nối qua, không vẽ như 0); điểm cuối là kỳ đang xem. */
  protected readonly spark = computed(() => {
    const k = this.kpi();
    const p = sparkPath(k.sparkline, 120, 24, 4);
    if (!p) return null;
    const raw = k.sparklineLabels[k.sparkline.length - 1] ?? '';
    return { ...p, label: raw.replace(/\/\d+$/, ''), xPct: (p.lastX / 120) * 100 };
  });

  protected toggleFormula(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.showFormula.update(v => !v);
  }
}
