import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatValue } from '../core/format';
import { Report } from '../core/models';
import { meterView } from './report-rules';

/**
 * Thẻ `gauge` (contract v1.19 mục 20.4, tỷ lệ lấp đầy bãi) vẽ bằng thanh lấp đầy ngang 0–100% kèm số lớn, không vẽ
 * đồng hồ (báo cáo UX mục 4). Không tô màu theo mức vì chưa có ngưỡng được duyệt. Bên dưới là các số đi kèm
 * (series `table`). Tỷ lệ null (vd chưa nhập sức chứa bãi ô tô) ghi rõ lý do, không vẽ thanh 0%.
 */
@Component({
  selector: 'app-report-meter',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let m = view();
    <div class="meter">
      @if (m.value != null) {
        <p class="meter__value"><b>{{ valueText() }}</b>@if (m.over) {<span class="meter__over">vượt sức chứa</span>}</p>
        <div class="meter__track" role="meter" [attr.aria-valuenow]="m.value" aria-valuemin="0" aria-valuemax="100"
          [attr.aria-label]="report().title + ': ' + valueText()">
          <span class="meter__bar" [style.width.%]="m.width"></span>
        </div>
        <div class="meter__scale" aria-hidden="true"><span>0%</span><span>50%</span><span>100%</span></div>
      } @else {
        <p class="meter__none">{{ missingText() }}</p>
      }
      @if (m.rows.length) {
        <dl class="meter__rows">
          @for (r of m.rows; track r.name) {
            <div><dt>{{ r.name }}</dt><dd>{{ fmt(r.value, r.decimals, r.unit) }}</dd></div>
          }
        </dl>
      }
    </div>
  `,
  styles: `
    :host { display: block; }
    .meter { display: grid; gap: 8px; padding-top: 4px; }
    .meter__value { display: flex; align-items: baseline; gap: 10px; margin: 0; b { font-size: 36px; font-weight: 650; letter-spacing: -0.02em; color: var(--text-1); } }
    .meter__over { font-size: 13px; font-weight: 600; color: var(--warning-text); }
    .meter__track { height: 14px; border-radius: 7px; background: var(--surface-2); box-shadow: inset 0 0 0 1px var(--border); overflow: hidden; }
    .meter__bar { display: block; height: 100%; min-width: 2px; border-radius: 7px; background: var(--series-1); }
    .meter__scale { display: flex; justify-content: space-between; font-size: 11px; color: var(--text-3); }
    .meter__none { margin: 8px 0; font-size: 14px; font-weight: 600; color: var(--text-2); }
    .meter__rows { display: grid; gap: 0; margin: 8px 0 0; padding-top: 8px; border-top: 1px solid var(--border); }
    .meter__rows div { display: flex; justify-content: space-between; gap: 12px; min-height: 30px; align-items: center; font-size: 13px; }
    .meter__rows dt { color: var(--text-2); }
    .meter__rows dd { margin: 0; font-weight: 600; font-variant-numeric: tabular-nums; }
  `,
})
export class ReportMeter {
  readonly report = input.required<Report>();
  /** Câu thay cho thanh khi tỷ lệ null (vd "Chưa nhập sức chứa bãi"). */
  readonly missingText = input('Chưa đủ số để tính tỷ lệ');

  protected readonly view = computed(() => meterView(this.report()));
  protected readonly valueText = computed(() => formatValue(this.view().value, 'percent', this.report().decimals ?? 1, '%'));

  protected fmt(v: number | null, decimals: number, unit: string): string {
    return formatValue(v, 'number', decimals, unit);
  }
}
