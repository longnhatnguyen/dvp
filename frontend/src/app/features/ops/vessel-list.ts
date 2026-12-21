import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { AuthService } from '../../core/auth';
import { formatNumber } from '../../core/format';
import { LiveVessel } from '../../core/models';
import { Icon } from '../../shared/icon';
import { PrintService } from '../../shared/print';
import { TvMode } from '../../core/tv-mode';
import { downloadOpsTable } from './ops-export';
import { clockText, dischargeShare, legProgress, vesselBadge, vesselProgress, vesselsTable } from './ops-rules';

/**
 * Tàu đang ở cầu (contract v1.19 mục 20.4, `LiveVesselDto`): mỗi tàu một thẻ gồm tiến độ Nhập/Xuất, năng suất so với
 * định mức và nhãn Đạt/Chậm (màu luôn kèm chữ). Tàu container không có tổng kế hoạch (TOS không có): chỉ ghi số đã làm,
 * không vẽ thanh tiến độ giả.
 */
@Component({
  selector: 'app-vessel-list',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './ops-shared.scss',
  host: { '[class.print-target]': 'printing()' },
  template: `
    <section class="card vl" [id]="'card-' + blockId()" tabindex="-1" [attr.aria-labelledby]="blockId() + '-title'" [attr.aria-busy]="loading() || null">
      <header class="vl__head">
        <h2 class="vl__title" [id]="blockId() + '-title'"><span class="vl__dot" aria-hidden="true"></span>{{ title() }}@if (!loading()) {<span class="vl__count"> ({{ vessels().length }} tàu)</span>}</h2>
        @if (canExport()) {
          <div class="card__actions">
            <button type="button" class="icon-btn" (click)="download()" [disabled]="loading() || !vessels().length" aria-label="Tải file Excel" title="Tải file Excel">
              <app-icon name="download" />
            </button>
            <button type="button" class="icon-btn" (click)="print.printCard(blockId())" [disabled]="loading() || !vessels().length"
              [attr.aria-label]="'In / PDF: ' + title()" title="In / PDF khối này"><app-icon name="printer" /></button>
          </div>
        }
      </header>

      @if (loading()) {
        <div class="vl__grid" aria-hidden="true">
          @for (i of [1, 2, 3]; track i) { <div class="skel-block vl__skel"></div> }
        </div>
        <span class="sr-only">Đang tải số liệu</span>
      } @else if (!vessels().length) {
        <p class="vl__empty">Không có tàu nào đang khai thác tại cầu lúc này.</p>
      } @else {
        <ul class="vl__grid">
          @for (v of shown(); track v.shipKey) {
            <li class="vs" [class.vs--slow]="v.status === 'slow'">
              <div class="vs__top">
                <div class="vs__id">
                  <p class="vs__name"><b translate="no">{{ v.shipId }}</b>@if (v.voyage) {<span class="vs__voy"> · {{ v.voyage }}</span>}
                    @if (v.berth) { <span class="vs__berth">Cầu {{ v.berth }}</span> }</p>
                  <p class="vs__meta">@if (v.operator) {Hãng: <b translate="no">{{ v.operator }}</b> • }Cập: <b>{{ clock(v.berthDate) }}</b></p>
                </div>
                @if (v.etc) {
                  <p class="vs__last"><span>Dự kiến xong (ETC)</span><b>{{ clock(v.etc, 'hôm nay') }}</b></p>
                } @else if (v.lastMove) {
                  <p class="vs__last"><span>Tác nghiệp cuối</span><b>{{ clock(v.lastMove, 'hôm nay') }}</b></p>
                }
              </div>

              @if (v.ds || v.ld) {
                @for (leg of v.legs; track leg.key) {
                  @if (leg.p; as p) {
                    <div class="vs__row">
                      <p class="vs__line"><span><span class="vs__key" [class]="'vs__key vs__key--' + leg.key" aria-hidden="true"></span>{{ leg.label }}:
                        <b>{{ num(leg.done) }}/{{ num(leg.plan) }} {{ unitWord() }}</b> ({{ pct(p.pct) }})</span>
                        <span>Chưa {{ leg.verb }}: <b>{{ num(p.left) }}</b></span></p>
                      <div class="vs__track" role="progressbar" [attr.aria-valuenow]="round(p.bar)" aria-valuemin="0" aria-valuemax="100"
                        [attr.aria-label]="leg.label + ' ' + v.shipId + ': ' + pct(p.pct)">
                        <span class="vs__bar" [class]="'vs__bar vs__bar--' + leg.key" [style.width.%]="p.bar"></span>
                      </div>
                    </div>
                  } @else {
                    <p class="vs__line vs__line--plain"><span><span class="vs__key" [class]="'vs__key vs__key--' + leg.key" aria-hidden="true"></span>{{ leg.label }}:
                      <b>{{ num(leg.done) }} {{ unitWord() }}</b></span></p>
                  }
                }
              } @else {
                @if (v.progress.pct != null) {
                  <div class="vs__row">
                    <p class="vs__line"><span>Đã làm: <b>{{ num(v.progress.done) }}/{{ num(v.progress.total) }} {{ unit() }}</b> ({{ pct(v.progress.pct) }})</span>
                      <span>Còn lại: <b>{{ num(v.remaining) }}</b></span></p>
                    <div class="vs__track" role="progressbar" [attr.aria-valuenow]="round(v.progress.pct)" aria-valuemin="0" aria-valuemax="100"
                      [attr.aria-label]="'Tiến độ ' + v.shipId + ': ' + pct(v.progress.pct)">
                      <span class="vs__bar vs__bar--ds" [style.width.%]="v.progress.dischargedPct"></span>
                      <span class="vs__bar vs__bar--ld" [style.width.%]="v.progress.loadedPct"></span>
                    </div>
                  </div>
                } @else if (v.share != null) {
                  <div class="vs__track vs__track--share" role="img"
                    [attr.aria-label]="'Tỷ trọng Nhập ' + pct(v.share) + ', Xuất ' + pct(100 - v.share) + ' trong số đã làm'">
                    <span class="vs__bar vs__bar--ds" [style.width.%]="v.share"></span>
                    <span class="vs__bar vs__bar--ld" [style.width.%]="100 - v.share"></span>
                  </div>
                }
                <dl class="vs__ops">
                  <div><dt><span class="vs__key vs__key--ds" aria-hidden="true"></span>Nhập:</dt><dd>{{ num(v.discharged) }} {{ unitWord() }}</dd></div>
                  <div><dt><span class="vs__key vs__key--ld" aria-hidden="true"></span>Xuất:</dt><dd>{{ num(v.loaded) }} {{ unitWord() }}</dd></div>
                </dl>
              }

              <div class="vs__foot">
                <div class="vs__rate">
                  <span class="vs__rate-label">Năng suất vs Định mức</span>
                  <p><b class="vs__rate-value" [attr.data-status]="v.status">{{ v.productivity == null ? '—' : rate(v.productivity) }}</b>
                    <span class="vs__norm">/ {{ v.norm == null ? 'chưa nhập' : rate1(v.norm) }} {{ rateUnit() }}</span></p>
                  @if (gap(v.productivity, v.norm); as g) {
                    <span class="vs__gap" [attr.data-status]="v.status">{{ g }}</span>
                  }
                </div>
                @if (v.badge.tone !== 'none') {
                  <span class="badge" [class]="'badge badge--' + v.badge.tone">
                    <app-icon [name]="v.badge.tone === 'good' ? 'check' : 'warning'" [size]="13" />{{ v.badge.label }}
                  </span>
                }
              </div>
            </li>
          }
        </ul>
        @if (tv() && hidden() > 0) {
          <p class="vl__more">+{{ hidden() }} tàu khác</p>
        } @else if (hidden() > 0) {
          <div class="card__foot">
            <button type="button" class="link-btn" (click)="all.set(true)">Xem tất cả {{ vessels().length }} tàu<span aria-hidden="true"> →</span></button>
          </div>
        }
        @if (noTotal() && !tv()) {
          <p class="vl__note">TOS chưa có số kế hoạch của một số tàu: chiều thiếu kế hoạch chỉ ghi số đã làm;
            tàu thiếu cả hai chiều có thanh mảnh là tỷ trọng Nhập/Xuất trong số đã làm, không phải tiến độ.</p>
        }
      }
    </section>
  `,
  styles: `
    :host { display: block; --c-ds: var(--series-1); --c-ld: #6a4ce2; }
    :host-context([data-theme='dark']) { --c-ld: #9b85f0; }
    .vl__head { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-bottom: 12px; }
    .vl__title { display: flex; align-items: center; gap: 8px; margin: 0; font-size: 14px; font-weight: 700; letter-spacing: .04em; text-transform: uppercase; color: var(--text-1); }
    .vl__dot { width: 8px; height: 8px; border-radius: 50%; background: var(--c-ds); flex: none; }
    .vl__count { font-weight: 600; color: var(--text-2); }
    .vl__more { margin: 8px 0 0; font-size: 13px; font-weight: 600; color: var(--text-2); }
    :host-context(html.tv) .vl__grid { grid-template-columns: repeat(3, minmax(0, 1fr)); }
    .vl__empty { margin: 4px 0; font-size: 14px; color: var(--text-2); }
    .vl__note { display: flex; align-items: center; flex-wrap: wrap; gap: 4px 6px; margin: 10px 0 0; font-size: 12px; color: var(--text-3); }
    .vl__grid { list-style: none; margin: 0; padding: 0; display: grid; gap: 12px; grid-template-columns: repeat(3, minmax(0, 1fr)); }
    @media (max-width: 1100px) { .vl__grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    @media (max-width: 700px) { .vl__grid { grid-template-columns: minmax(0, 1fr); } }
    .vl__skel { height: 200px; }
    .vs { display: grid; gap: 10px; align-content: start; padding: 14px 16px; border: 1px solid var(--border); border-radius: 10px; background: var(--surface); }
    .vs--slow { border-color: color-mix(in srgb, var(--critical-text) 50%, var(--border)); background: color-mix(in srgb, var(--critical-soft) 45%, var(--surface)); }
    .vs__top { display: flex; align-items: flex-start; justify-content: space-between; gap: 10px; }
    .vs__id { min-width: 0; display: grid; gap: 4px; }
    .vs__name { display: flex; align-items: baseline; flex-wrap: wrap; gap: 2px 6px; margin: 0;
      b { font-size: 16px; font-weight: 700; text-transform: uppercase; letter-spacing: .01em; } }
    .vs__voy { font-size: 12px; color: var(--text-2); }
    .vs__berth { font-size: 12px; font-weight: 600; color: var(--text-1); padding: 1px 8px; border-radius: 999px; background: var(--surface-2); border: 1px solid var(--border); }
    .vs__meta { margin: 0; font-size: 12px; color: var(--text-2); b { color: var(--text-1); font-weight: 600; } }
    .vs__last { display: grid; justify-items: end; gap: 1px; margin: 0; flex: none; text-align: right; font-size: 11px; color: var(--text-2);
      b { font-size: 13px; color: var(--c-ds); font-variant-numeric: tabular-nums; } }
    .vs__row { display: grid; gap: 4px; }
    .vs__line--plain { justify-content: flex-start; }
    .vs__line .vs__key { margin-right: 6px; vertical-align: -1px; }
    .vs__line { display: flex; justify-content: space-between; gap: 8px; margin: 0; font-size: 13px; color: var(--text-2); b { color: var(--text-1); } }
    .vs__track { display: flex; gap: 2px; height: 10px; border-radius: 5px; background: var(--surface-2); overflow: hidden;
      border: 1px solid var(--border-strong); box-sizing: content-box; }
    .vs__gap { display: block; margin-top: 2px; font-size: 12px; font-weight: 600; color: var(--text-2); }
    .vs__gap[data-status='slow'] { color: var(--critical-text); }
    .vs__gap[data-status='ok'] { color: var(--good-text); }
    .vs__track--share { height: 6px; }
    .vs__bar { display: block; height: 100%; }
    .vs__bar--ds, .vs__key--ds { background: var(--c-ds); }
    .vs__bar--ld, .vs__key--ld { background: var(--c-ld); }
    .vs__ops { display: flex; gap: 20px; margin: 0; font-size: 13px; }
    .vs__ops div { display: flex; align-items: center; gap: 6px; }
    .vs__ops dt { display: inline-flex; align-items: center; gap: 6px; color: var(--text-2); }
    .vs__ops dd { margin: 0; font-weight: 700; color: var(--text-1); font-variant-numeric: tabular-nums; }
    .vs__key { display: inline-block; width: 10px; height: 10px; border-radius: 2px; }
    .vs__foot { display: flex; align-items: flex-end; justify-content: space-between; gap: 8px; padding-top: 10px; border-top: 1px solid var(--border); }
    .vs__rate { display: grid; gap: 2px; p { margin: 0; } }
    .vs__rate-label { font-size: 12px; color: var(--text-2); }
    .vs__rate-value { font-size: 24px; font-weight: 700; line-height: 1.1; color: var(--text-1); font-variant-numeric: tabular-nums; }
    .vs__rate-value[data-status='ok'] { color: var(--good-text); }
    .vs__rate-value[data-status='slow'] { color: var(--critical-text); }
    .vs__norm { margin-left: 4px; font-size: 12px; color: var(--text-2); }
  `,
})
export class VesselList {
  readonly vessels = input.required<LiveVessel[]>();
  readonly title = input.required<string>();
  /** Đơn vị đếm: "cont" hoặc "xe". */
  readonly unit = input.required<string>();
  readonly rateUnit = input.required<string>();
  /** Mã khối theo mã quyền (`opc_now_vessels`, `opr_now_vessels`), làm id thẻ để in riêng. */
  readonly blockId = input.required<string>();
  readonly canExport = input(false);
  readonly loading = input(false);
  /** Dòng "Nguồn số liệu" của file Excel. */
  readonly source = input('');

  protected readonly print = inject(PrintService);
  private readonly auth = inject(AuthService);
  protected readonly printing = computed(() => this.print.cardId() === this.blockId());

  /** Mốc số liệu: giờ cùng ngày thì chỉ ghi HH:mm. */
  readonly asOf = input<string | null>(null);

  protected readonly view = computed(() =>
    this.vessels().map(v => {
      const ds = legProgress(v.discharged, v.dischargePlan);
      const ld = legProgress(v.loaded, v.loadPlan);
      return {
        ...v, badge: vesselBadge(v), progress: vesselProgress(v), share: dischargeShare(v), ds, ld,
        legs: [
          { key: 'ds', label: 'Nhập', verb: 'nhập', done: v.discharged, plan: v.dischargePlan ?? null, p: ds },
          { key: 'ld', label: 'Xuất', verb: 'xuất', done: v.loaded, plan: v.loadPlan ?? null, p: ld },
        ],
      };
    }),
  );
  /** Thẻ gọn 6 tàu (thứ tự server); in hoặc bấm "Xem tất cả" thì hiện đủ. */
  protected readonly all = signal(false);
  /** Chế độ TV: 3 tàu đầu (thứ tự server) kèm "+N tàu", để cả màn vừa một khung hình. */
  protected readonly tv = inject(TvMode).on;
  protected readonly shown = computed(() =>
    this.tv() ? this.view().slice(0, 3) : this.all() || this.printing() ? this.view() : this.view().slice(0, 6));
  protected readonly hidden = computed(() => this.view().length - this.shown().length);
  protected readonly noTotal = computed(() => this.view().some(v => (!v.ds || !v.ld) && v.progress.pct == null));
  /** "Cont" / "Xe" sau số Nhập, Xuất. */
  protected readonly unitWord = computed(() => this.unit().charAt(0).toUpperCase() + this.unit().slice(1));

  protected clock(iso: string | null, today = ''): string {
    return clockText(iso, this.asOf(), today);
  }
  /** "Thấp hơn định mức 10,6 moves/h (−42%)" / "Cao hơn định mức …"; null khi thiếu số. */
  protected gap(value: number | null | undefined, norm: number | null | undefined): string | null {
    if (value == null || norm == null || norm <= 0) return null;
    const d = value - norm;
    const pct = Math.round((Math.abs(d) / norm) * 100);
    if (Math.abs(d) < 0.05) return 'Bằng định mức';
    return `${d < 0 ? '▼ Thấp hơn' : '▲ Cao hơn'} định mức ${formatNumber(Math.abs(d), 1)} ${this.rateUnit()} (${d < 0 ? '−' : '+'}${pct}%)`;
  }
  protected rate1(v: number): string {
    return formatNumber(v, 1);
  }
  protected round(v: number): number {
    return Math.round(v);
  }
  protected num(v: number | null | undefined): string {
    return v == null ? '—' : formatNumber(v);
  }
  protected rate(v: number): string {
    return formatNumber(v, Number.isInteger(v) ? 0 : 1);
  }
  protected pct(v: number | null): string {
    return v == null ? '—' : `${formatNumber(v, 1)}%`;
  }

  protected download(): void {
    if (!this.canExport()) return;
    downloadOpsTable(vesselsTable(this.vessels(), this.unit(), this.rateUnit()), this.title(), this.auth.me(), this.source());
  }
}
