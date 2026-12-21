import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { formatParts, formatValue, kpiComparisons } from '../core/format';
import { KpiValue } from '../core/models';
import { Icon, IconName } from './icon';
import { dotAt, nearestIndex, sparkPath } from './kpi-spark';
import { TrendTone, trendLevel, trendTone } from './kpi-trend';

type StatusKey = 'good' | 'warning' | 'critical';

/** Nhãn trạng thái của KPI có ngưỡng cố định (contract v1.6: `empty_ratio`, `berth_occupancy`). */
const STATUS: Record<StatusKey, { label: string; icon: IconName }> = {
  good: { label: 'Trong ngưỡng', icon: 'check' },
  warning: { label: 'Cần theo dõi', icon: 'warning' },
  critical: { label: 'Vượt ngưỡng', icon: 'critical' },
};

/** Nhãn trạng thái của KPI so với định mức nhập tay (v1.19, `targetLabel = "Định mức"`). */
const NORM_STATUS: Record<StatusKey, { label: string; icon: IconName }> = {
  good: { label: 'Đạt định mức', icon: 'check' },
  warning: { label: 'Sát định mức', icon: 'warning' },
  critical: { label: 'Chậm định mức', icon: 'critical' },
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
  /** Dòng so ngưỡng: màu theo `status`. Dòng cùng kỳ: màu theo so cùng kỳ khi KPI không có ngưỡng. */
  tone: StatusKey | `trend-${TrendTone}` | 'neutral';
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
  /** Nhãn kỳ so sánh của API (contract v1.7 `compareLabel`, vd "Kỳ trước 01–17/11/2026", "Cùng kỳ 2025"). */
  readonly compareLabel = input<string | null>(null);

  /** Câu thay cho "Chưa có số liệu cho kỳ này" khi số null vì thiếu số nhập tay (v1.19: "Chưa nhập kế hoạch"). */
  readonly emptyText = input<string | null>(null);
  /** Dòng phụ khi có số nhưng không có dòng so sánh nào (v1.19: "Chưa nhập định mức"). */
  readonly hint = input<string | null>(null);

  /** Nhãn dòng so sánh; thiếu thì "Cùng kỳ". */
  protected readonly cmpLabel = computed(() => this.compareLabel() || 'Cùng kỳ');
  /** Như trên, viết thường chữ đầu để ghép sau "so với". */
  protected readonly cmpLower = computed(() => {
    const l = this.cmpLabel();
    return l.charAt(0).toLowerCase() + l.slice(1);
  });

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
    if (!s) return null;
    // v1.19: KPI so với định mức nhập tay dùng cùng chữ với thẻ tàu ("Đạt/Chậm định mức"), không gọi là "ngưỡng".
    return this.kpi().targetLabel === 'Định mức' ? NORM_STATUS[s] : STATUS[s];
  });

  /**
   * Đánh giá so cùng kỳ của KPI không có ngưỡng: màu theo `direction` (`trendTone`), độ đậm theo mức chênh (`trendLevel`).
   * Dùng cho viền trái, huy hiệu và số chênh lệch của dòng "Cùng kỳ" (mẫu kpi-tiles.png). KPI có ngưỡng thì theo `status`.
   */
  protected readonly trend = computed(() => {
    const k = this.kpi();
    if (this.status() || k.value == null) return null;
    const line = kpiComparisons(k).find(l => l.kind === 'yoy');
    if (!line || line.gap.sign === 0) return null;
    const up = line.gap.sign > 0;
    const level = k.previous == null ? 1 : trendLevel(k.value, k.previous, k.format === 'percent');
    return { up, tone: trendTone(k.direction, up), level, pct: k.format === 'percent' ? line.gap.abs : line.gap.pct };
  });

  /** Lớp màu của cả ô: theo `status` nếu có ngưỡng, không thì theo so cùng kỳ. */
  protected readonly toneClass = computed(() => {
    const t = this.trend();
    return 'tile--' + (this.status() ?? (t ? 'trend-' + t.tone : 'none'));
  });

  protected readonly yoyBadge = computed(() => {
    const t = this.trend();
    if (!t?.pct) return null;
    return { up: t.up, text: keepUnit(t.pct), cls: `badge badge--trend badge--l${t.level}` };
  });

  protected readonly lines = computed<LineView[]>(() => {
    const k = this.kpi();
    const st = this.status();
    const trend = this.trend();
    return kpiComparisons(k).map(c => ({
      kind: c.kind,
      label: c.kind === 'yoy' ? this.cmpLabel() : c.label,
      reference: keepUnit(c.reference),
      delta: keepUnit(c.gap.text),
      tone: c.kind === 'plan' && st ? st : c.kind === 'yoy' && trend ? `trend-${trend.tone}` : 'neutral',
    }));
  });

  protected readonly ariaLabel = computed(() => {
    const k = this.kpi();
    const scope = this.scopeName();
    const head = `${k.name}${scope ? ' · ' + scope : ''}: ${k.value == null ? 'chưa có số liệu' : formatValue(k.value, k.format, k.decimals, k.unit)}`;
    const lines = this.lines().map(l => `${l.label} ${l.reference}, chênh ${l.delta}`);
    return [head, this.statusView()?.label ?? null, ...lines].filter(Boolean).join('. ');
  });

  /** Tháng đang rê chuột trên sparkline; null = chấm ở kỳ đang xem (điểm cuối). */
  protected readonly hoverIdx = signal<number | null>(null);

  /**
   * Sparkline 12 tháng: đứt nét ở tháng không có số (không nối qua, không vẽ như 0); chấm mặc định ở kỳ đang xem.
   * Rê chuột thì chấm chạy theo tháng có số gần nhất và nhãn hiện số của tháng đó.
   */
  protected readonly spark = computed(() => {
    const k = this.kpi();
    const p = sparkPath(k.sparkline, 120, 24, 4);
    if (!p) return null;
    const h = this.hoverIdx();
    const pt = h != null ? p.pts[h] : null;
    if (pt && h != null) {
      const xPct = (pt.x / 120) * 100;
      const label = `${k.sparklineLabels[h] ?? ''}: ${formatValue(k.sparkline[h], k.format, k.decimals, k.unit)}`;
      return { line: p.line, dot: dotAt(pt.x, pt.y), label, xPct, shift: xPct > 70 ? -100 : xPct < 30 ? 0 : -50 };
    }
    const raw = k.sparklineLabels[k.sparkline.length - 1] ?? '';
    return { line: p.line, dot: p.dot, label: raw.replace(/\/\d+$/, ''), xPct: (p.lastX / 120) * 100, shift: -50 };
  });

  protected onSparkMove(e: PointerEvent): void {
    const r = (e.currentTarget as Element).getBoundingClientRect();
    this.hoverIdx.set(r.width ? nearestIndex(this.kpi().sparkline, (e.clientX - r.left) / r.width) : null);
  }

  protected toggleFormula(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.showFormula.update(v => !v);
  }
}
