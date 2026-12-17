import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Tone, formatParts, formatValue, gapTone, kpiComparisons, targetShort } from '../core/format';
import { MockLabel, planIsMockForTos } from '../core/data-source';
import { CompareMode, KpiValue } from '../core/models';
import { Icon, IconName } from './icon';

interface StatusView {
  key: 'good' | 'warning' | 'critical';
  /** Phần luôn hiện. */
  label: string;
  /** Mốc so, ẩn ở ô hẹp: " KH", " chỉ tiêu". */
  ref: string;
  icon: IconName;
}

/** Nối số với đơn vị bằng khoảng trắng không ngắt: "27,5 tỷ" không bị tách khi dòng phải xuống. */
function keepUnit(s: string): string {
  return s.replace(/(\d) (?=\S)/g, '$1\u00a0');
}

interface LineView {
  kind: 'plan' | 'yoy';
  label: string;
  reference: string;
  delta: string;
  primary: boolean;
  /** Màu hiển thị: chỉ dòng theo kịch bản đang chọn mới có màu. */
  tone: Tone;
  /** Tốt hay xấu của chênh lệch, đọc thành chữ cho trình đọc màn hình ở mọi dòng. */
  effect: Tone;
}

/**
 * Ô KPI. Quản lý theo ngoại lệ: đạt thì chỉ có chữ xám, chỉ "cần theo dõi" và "chưa đạt" mới có huy hiệu màu.
 * Trạng thái luôn tính theo KH hoặc chỉ tiêu (API), nên huy hiệu ghi rõ mốc so.
 * Dòng so sánh theo lựa chọn "So với" đứng đầu, in đậm và là dòng duy nhất được tô màu.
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
  /** Có link → cả ô là liên kết sang tab chi tiết (Tổng quan). */
  readonly link = input<string | null>(null);
  /** Kịch bản "So với" của số liệu đang hiện (lấy từ response). */
  readonly compare = input<CompareMode>('plan');
  /** Tên phòng khi số nhân sự, lương chỉ tính trên một phòng (contract mục 8, `scope`). */
  readonly scope = input<string | null>(null);
  /** Nhãn "Số mock"/"KH mock" (contract v1.4, nguồn số); null khi không cần gắn. */
  readonly mock = input<MockLabel | null>(null);

  protected readonly showFormula = signal(false);

  protected readonly parts = computed(() => {
    const k = this.kpi();
    return formatParts(k.value, k.format, k.decimals, k.unit);
  });

  /** Chỉ số nhân sự, lương mới tính theo phòng; các ô khác vẫn là số toàn cảng. */
  protected readonly scopeName = computed(() => (this.kpi().tab === 'workforce' ? this.scope() : null));

  /** Trạng thái do API tính theo KH hoặc chỉ tiêu, không đổi theo "So với", nên ghi rõ mốc so. */
  protected readonly status = computed<StatusView | null>(() => {
    const k = this.kpi();
    const short = targetShort(k.targetLabel);
    const ref = ' ' + (short === 'KH' ? short : short.toLowerCase());
    switch (k.status) {
      case 'good': return { key: 'good', label: 'Đạt', ref, icon: 'check' };
      case 'warning': return { key: 'warning', label: 'Cần theo dõi', ref: ' ·' + ref, icon: 'warning' };
      case 'critical': return { key: 'critical', label: 'Chưa đạt', ref, icon: 'critical' };
      default: return null;
    }
  });

  protected readonly lines = computed<LineView[]>(() => {
    const k = this.kpi();
    const mode = this.compare();
    return kpiComparisons(k)
      .sort((a, b) => Number(b.kind === mode) - Number(a.kind === mode))
      .map(c => {
        const primary = c.kind === mode;
        const effect: Tone = c.kind === 'plan' && planIsMockForTos(k) ? 'neutral' : gapTone(c.gap, k.direction);
        return {
          kind: c.kind, label: c.label, reference: keepUnit(c.reference), delta: keepUnit(c.gap.text), primary,
          tone: primary ? effect : 'neutral', effect,
        };
      });
  });

  protected readonly ariaLabel = computed(() => {
    const k = this.kpi();
    const s = this.status();
    const scope = this.scopeName();
    const head = `${k.name}${scope ? ' · ' + scope : ''}: ${formatValue(k.value, k.format, k.decimals, k.unit)}`;
    const effect = { good: ', thuận lợi', bad: ', bất lợi', neutral: '' };
    const lines = this.lines().map(l => `${l.label} ${l.reference}, chênh ${l.delta}${effect[l.effect]}`);
    return [head, this.mock()?.detail ?? null, s ? s.label + s.ref : null, ...lines].filter(Boolean).join('. ');
  });

  /** Sparkline 12 tháng, nét mảnh màu trung tính, điểm cuối (kỳ đang xem) màu nhấn. Polyline thuần, không cần thư viện. */
  protected readonly spark = computed(() => {
    const data = this.kpi().sparkline;
    const points = data.map((v, i) => ({ v, i })).filter((x): x is { v: number; i: number } => x.v != null);
    if (points.length < 2) return null;
    const w = 120, h = 22, pad = 3;
    const min = Math.min(...points.map(x => x.v));
    const max = Math.max(...points.map(x => x.v));
    const span = max - min || 1;
    const xy = points.map(({ v, i }) => [(i / (data.length - 1)) * w, h - pad - ((v - min) / span) * (h - pad * 2)]);
    const line = xy.map(([x, y], i) => `${i ? 'L' : 'M'}${x.toFixed(1)},${y.toFixed(1)}`).join('');
    const [lx, ly] = xy[xy.length - 1];
    // Đoạn dài 0 với đầu tròn và non-scaling-stroke thành chấm tròn, không bị méo khi SVG giãn ngang.
    return { line, dot: `M${lx.toFixed(1)},${ly.toFixed(1)}h0`, w, h };
  });

  protected toggleFormula(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.showFormula.update(v => !v);
  }
}
