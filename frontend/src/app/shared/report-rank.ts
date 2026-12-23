import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatNumber, formatValue } from '../core/format';
import { Report } from '../core/models';
import { CARGO_TYPE_REPORT_ID, rankWithOther, topNOf } from './report-rules';

/** Danh từ đếm của thẻ xếp hạng, cho "Tổng cộng 14 hãng". */
export const RANK_NOUN: Record<string, string> = {
  tp_lines: 'hãng', rr_operators: 'hãng',
  // Contract v1.19 (id báo cáo theo mã gốc của mục 20.2).
  opc_pd_lines: 'hãng', opr_pd_makers: 'hãng', opc_now_stock_line: 'hãng', opr_now_stock_maker: 'hãng', opc_pd_cy: 'nhóm',
  [CARGO_TYPE_REPORT_ID]: 'loại',
};

/**
 * Xếp hạng thanh ngang (mẫu mix-and-operators.png): thẻ gọn Top 5 + "Khác (N)" + dòng tổng; bản phóng to (`all`) hiện đủ.
 * Một màu cho mọi thanh (màu theo thực thể, không theo hạng); "Khác" xám.
 */
@Component({
  selector: 'app-report-rank',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let rk = view();
    <ol class="rank" [class.rank--big]="all()" [class.rank--wide]="wideNames()">
      @for (x of rk.rows; track x.name) {
        <li class="rank__row" [title]="x.name + ': ' + x.valueText + ' (' + x.shareText + ')'">
          <span class="rank__name" translate="no">{{ x.name }}</span>
          <span class="rank__track" aria-hidden="true"><span class="rank__bar" [style.width.%]="x.width"></span></span>
          <span class="rank__val"><b>{{ x.valueText }}</b> <span class="muted">({{ x.shareText }})</span></span>
        </li>
      }
      @if (rk.other; as o) {
        <li class="rank__row rank__row--other">
          <span class="rank__name">{{ o.name }}</span>
          <span class="rank__track" aria-hidden="true"><span class="rank__bar rank__bar--other" [style.width.%]="o.width"></span></span>
          <span class="rank__val"><b>{{ o.valueText }}</b> <span class="muted">({{ o.shareText }})</span></span>
        </li>
      }
    </ol>
    <p class="rank__total"><span>Tổng cộng {{ rk.count }} {{ rk.noun }}</span><b>{{ rk.totalText }} (100%)</b></p>
  `,
  styles: `
    :host { display: block; }
    .muted { color: var(--text-3); font-weight: 400; }
.rank { list-style: none; margin: 0; padding: 0; display: grid; gap: 6px; }
.rank__row { display: grid; grid-template-columns: minmax(48px, 72px) minmax(0, 1fr) auto; align-items: center; gap: 12px; min-height: 30px; font-size: 13px; }
.rank--big .rank__row { grid-template-columns: minmax(56px, 120px) minmax(0, 1fr) auto; }
/* Tỷ trọng theo nhóm, hãng xe (v1.19): tên dài hơn mã hãng tàu. */
.rank--wide .rank__row { grid-template-columns: minmax(64px, 168px) minmax(0, 1fr) auto; }
.rank__row--other { margin-top: 4px; padding-top: 8px; border-top: 1px dashed var(--border); color: var(--text-2); }
.rank__name { font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.rank__row--other .rank__name { font-weight: 500; }
.rank__track { height: 16px; border-radius: 4px; background: var(--surface-2); overflow: hidden; }
.rank__bar { display: block; height: 100%; min-width: 2px; border-radius: 4px; background: var(--series-1); }
.rank__bar--other { background: var(--text-3); opacity: 0.6; }
.rank__val { min-width: 92px; text-align: right; white-space: nowrap; font-variant-numeric: tabular-nums; b { font-weight: 600; } }
.rank__total { display: flex; justify-content: space-between; gap: 8px; margin: 12px 0 0; padding-top: 10px; border-top: 1px solid var(--border); font-size: 13px; color: var(--text-2); b { color: var(--text-1); font-variant-numeric: tabular-nums; } }

  `,
})
export class ReportRank {
  readonly report = input.required<Report>();
  /** true: đủ mọi mục (bản phóng to); false: Top 5 + "Khác". */
  readonly all = input(false);

  /** Tên dài hơn mã hãng tàu: cột tên rộng hơn. */
  protected readonly wideNames = computed(() => this.report().kind === 'donut' || this.report().id === CARGO_TYPE_REPORT_ID);

  protected readonly view = computed(() => {
    const r = this.report();
    const actual = r.series.find(s => s.role === 'actual');
    const ranked = rankWithOther(r.categories, actual?.data ?? [], this.all() ? Infinity : topNOf(r));
    const max = ranked.rows[0]?.value || 1;
    const fmt = (v: number) => formatValue(v, r.format, r.decimals, '');
    const pct = (s: number) => `${formatNumber(s, s > 0 && s < 1 ? 1 : 0)}%`;
    const row = (x: { name: string; value: number; share: number }) => ({ ...x, width: (x.value / max) * 100, valueText: fmt(x.value), shareText: pct(x.share) });
    return {
      rows: ranked.rows.map(row),
      other: ranked.other ? row(ranked.other) : null,
      count: ranked.count,
      noun: RANK_NOUN[r.id] ?? 'mục',
      totalText: formatValue(ranked.total, r.format, r.decimals, r.unit),
    };
  });
}
