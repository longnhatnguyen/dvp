import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatNumber, formatValue } from '../core/format';
import { SegmentGroup } from '../core/models';

/**
 * Cơ cấu sản lượng (mẫu mix-and-operators.png): mỗi nhóm một thanh 100%, tổng kèm chip đơn vị (TEU/cont),
 * % ghi trong thanh khi đủ chỗ, chú giải có số tuyệt đối. Vẽ bằng HTML, không cần ECharts.
 */
@Component({
  selector: 'app-report-segments',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="segments">
      @for (g of view(); track g.label) {
        <div class="segments__group">
          <div class="segments__head">
            <span>{{ g.label }}</span>
            <span class="segments__total">{{ g.total }}<span class="chip-unit" [class.chip-unit--alt]="g.alt">{{ g.unit }}</span></span>
          </div>
          <div class="segments__bar" role="img" [attr.aria-label]="g.aria">
            @for (p of g.parts; track p.name) {
              <span class="segments__part" [style.flex-grow]="p.share" [style.background]="'var(--series-' + p.slot + ')'"
                [attr.title]="p.name + ': ' + p.value + ' (' + p.shareText + ')'">@if (p.inside) {<span class="segments__pct">{{ p.shareText }}</span>}</span>
            }
          </div>
          <ul class="segments__legend">
            @for (p of g.parts; track p.name) {
              <li>
                <span class="swatch" [style.background]="'var(--series-' + p.slot + ')'"></span>
                <b>{{ p.name }}</b>
                <span class="muted">{{ p.value }}</span>
                @if (!p.inside) { <span class="muted">({{ p.shareText }})</span> }
              </li>
            }
          </ul>
        </div>
      }
    </div>
  `,
  styles: `
.segments { display: grid; gap: 20px; }
.segments__head { display: flex; justify-content: space-between; align-items: center; gap: 8px; font-size: 13px; font-weight: 600; margin-bottom: 6px; }
.segments__total { display: inline-flex; align-items: center; gap: 6px; font-variant-numeric: tabular-nums; }
.chip-unit {
  display: inline-flex; align-items: center; height: 20px; padding: 0 7px; border-radius: 5px;
  border: 1px solid var(--border); background: var(--surface-2); color: var(--text-2); font-size: 11px; font-weight: 600;
}
// Đơn vị khác nhóm đầu (cont so với TEU): đổi khung để không đọc nhầm đơn vị.
.chip-unit--alt { border-color: var(--warning-text); color: var(--warning-text); background: var(--warning-soft); }
.segments__bar { display: flex; gap: 2px; height: 28px; border-radius: 6px; overflow: hidden; }
.segments__part { display: flex; align-items: center; min-width: 3px; flex-basis: 0; padding: 0 8px; overflow: hidden; }
.segments__part:last-child:not(:first-child) { justify-content: flex-end; }
.segments__pct { font-size: 12px; font-weight: 600; color: #fff; white-space: nowrap; font-variant-numeric: tabular-nums; }
.segments__legend {
  list-style: none; margin: 8px 0 0; padding: 0;
  display: flex; flex-wrap: wrap; gap: 4px 20px; font-size: 12px;
  li { display: flex; align-items: center; gap: 6px; }
  b { font-weight: 600; color: var(--text-1); }
}
.swatch { width: 10px; height: 10px; border-radius: 3px; flex: none; }
.muted { color: var(--text-3); font-weight: 400; }

  `,
})
export class ReportSegments {
  readonly groups = input.required<readonly SegmentGroup[]>();

  protected readonly view = computed(() => {
    const groups = this.groups();
    const firstUnit = groups[0]?.unit;
    return groups.map(g => {
      const total = g.parts.reduce((s, p) => s + p.value, 0);
      const parts = g.parts.map((p, i) => {
        const share = total ? (p.value / total) * 100 : 0;
        return {
          name: p.name, share, shareText: `${formatNumber(share, 1)}%`, inside: share >= 9,
          value: formatValue(p.value, 'number', 0, g.unit), slot: i + 1,
        };
      });
      return {
        label: g.label, total: formatNumber(total, 0), unit: g.unit,
        // Đơn vị khác nhóm đầu (cont so với TEU): đổi màu chip để không đọc nhầm đơn vị.
        alt: g.unit !== firstUnit,
        aria: `${g.label}, tổng ${formatValue(total, 'number', 0, g.unit)}: ` + parts.map(p => `${p.name} ${p.value}, ${p.shareText}`).join('; '),
        parts,
      };
    });
  });
}
