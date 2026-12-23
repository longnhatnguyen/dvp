import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal } from '@angular/core';
import { AuthService } from '../../core/auth';
import { TARGETS_PAGE, canEditTargets, errorKind, hasPermission, toProblem } from '../../core/auth-rules';
import { DashboardState } from '../../core/dashboard-state';
import { exportSourceText, lastSyncText, periodIsEmpty } from '../../core/data-source';
import { Direction, KpiValue, LiveDto, Report } from '../../core/models';
import { OpsMode, OpsModule, opsTab } from '../../core/tabs';
import { TvMode } from '../../core/tv-mode';
import { leadLayout } from '../../core/lead-layout';
import { liveSummary, opsPeriodSummary } from '../../core/period-summary';
import { AccessEmpty } from '../../shared/access-empty';
import { KpiTile } from '../../shared/kpi-tile';
import { LoadState, PageState } from '../../shared/page-state';
import { PeriodEmpty } from '../../shared/period-empty';
import { ReportCard } from '../../shared/report-card';
import { AUTO_RELOAD_MS, asOfText, liveIsEmpty } from './ops-rules';
import { TrucksTable } from './trucks-table';
import { VesselList } from './vessel-list';

/** KPI kế hoạch (contract v1.19 mục 20.3): null nghĩa là chưa nhập kế hoạch tháng nào đó trong kỳ. */
const PLAN_KPIS = new Set(['teu_plan', 'teu_plan_pct', 'roro_plan', 'roro_plan_pct']);
/** KPI của chế độ Hiện tại có `target` = định mức (20.4). */
const NORM_KPIS = new Set(['now_disch_bph', 'now_load_bph', 'now_bph', 'now_truck_minutes', 'now_uph']);

function dropsData(error: unknown): boolean {
  if (!error) return false;
  const kind = errorKind(toProblem(error));
  return kind === 'unauthenticated' || kind === 'forbidden' || kind === 'must_change';
}

/**
 * Màn Điều hành Container / Điều hành Ô tô (contract v1.19 mục 20), bố cục theo trang Trung tâm ĐHKT:
 * - Hiện tại (`GET /api/live/{tab}`): tàu ở cầu → chỉ tiêu → so sánh hiện tại với bình quân → xe quá chuẩn → bãi;
 *   tự tải lại mỗi 5 phút, ghi "Số liệu lúc HH:mm dd/MM".
 * - Định kỳ (`GET /api/dashboard/{tab}`, kỳ trên URL như mọi màn): chỉ tiêu kỳ → lưới báo cáo.
 * Mỗi khối chỉ hiện khi có trong response (server đã lọc theo quyền). Chế độ TV: tự tải lại mỗi 5 phút ở cả hai chế độ.
 */
@Component({
  selector: 'app-ops-page',
  imports: [AccessEmpty, KpiTile, PageState, PeriodEmpty, ReportCard, TrucksTable, VesselList],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-state [resource]="load" [hasData]="hasData()" [title]="title()" [periodLabel]="periodLabel()" [syncLine]="syncLine()"
      [compareLabel]="dash.data()?.compareLabel ?? null" [busyLabel]="mode() === 'now' ? 'Đang cập nhật số liệu' : null" [showDataEnd]="mode() === 'period'">
      @if (mode() === 'now') {
        @if (live(); as d) {
          @if (!d.kpis.length && !d.reports.length && d.vessels === null && d.trucks === null) {
            <app-access-empty [screen]="title()" />
          } @else if (liveEmpty() && !loading()) {
            <div class="card ops-empty" role="status">
              <p class="ops-empty__title">{{ d.asOf ? 'Chưa có hoạt động nào lúc này' : 'Chưa có số liệu Hiện tại' }}</p>
              <p class="ops-empty__text">{{ d.asOf ? 'Không có tàu ở cầu, xe trong cảng hay hàng trong bãi theo lần đồng bộ gần nhất.' : 'TOS chưa được đồng bộ lần nào. Số liệu hiện ra sau lần đồng bộ đầu tiên.' }}</p>
            </div>
          } @else {
            @if (nowText(); as text) {
              <section class="card brief" aria-label="Tóm tắt hiện tại"><p class="brief__label">Hiện tại</p><p class="brief__text">{{ text }}</p></section>
            }
            <div class="ops-now" [class.ops-now--trucks]="!!d.trucks">
            @if (d.vessels !== null) {
              <app-vessel-list [vessels]="d.vessels" [title]="vesselTitle()" [unit]="unit()" [rateUnit]="rateUnit()" [loading]="loading()"
                [blockId]="module() + '_now_vessels'" [asOf]="d.asOf" [canExport]="can('now_vessels.export')" [source]="liveSource()" />
            }
            @if (d.kpis.length) {
              <section class="kpi-grid ops-kpis" aria-label="Chỉ tiêu hiện tại">
                @for (k of d.kpis; track k.code) {
                  <app-kpi-tile [kpi]="k" [loading]="loading()" [emptyText]="emptyText(k)" [hint]="hint(k)" />
                }
              </section>
            }
            <div class="ops-mid" [class.ops-mid--solo]="!compare().length || !d.trucks">
            @if (compare().length) {
              <section class="report-grid ops-compare" aria-label="So sánh hiện tại và bình quân">
                @for (r of compare(); track r.id) {
                  <app-report-card [report]="r" [source]="liveSource()" [loading]="loading()" [targetLink]="targetLink()" />
                }
              </section>
            }
            @if (d.trucks; as t) {
              <app-trucks-table class="ops-block" [trucks]="t" [asOf]="d.asOf" [loading]="loading()" [canExport]="can('now_trucks.export')" [source]="liveSource()" />
            }
            </div>
            @if (others().length) {
              <section class="ops-grid-3" aria-label="Bãi và năng suất">
                @for (r of others(); track r.id) {
                  <app-report-card [report]="r" [source]="liveSource()" [loading]="loading()" [targetLink]="targetLink()" />
                }
              </section>
            }
            </div>
          }
        }
      } @else {
        @if (dash.data(); as d) {
          @if (!d.kpis.length && !d.reports.length) {
            <app-access-empty [screen]="title()" />
          } @else if (periodEmpty() && !loading()) {
            <app-period-empty [periodLabel]="d.period.label" [whole]="true" />
          } @else {
            @if (!loading() && periodText(); as text) {
              <section class="card brief" aria-label="Tóm tắt kỳ"><p class="brief__label">{{ d.period.label }}</p><p class="brief__text">{{ text }}</p></section>
            }
            @if (d.kpis.length) {
              <section class="kpi-grid ops-kpis" aria-label="Chỉ tiêu kỳ" [class.ov-kpis--lead]="lead()" [style.--lead-units]="lead()?.units" [style.--lead-fr]="leadFr()">
                @for (k of d.kpis; track k.code) {
                  <app-kpi-tile [class.lead]="lead() && $first" [class.minor]="lead() && !$first" [style.--span]="lead()?.spans?.[$index - 1]"
                    [kpi]="k" [compareLabel]="d.compareLabel" [loading]="loading()" [emptyText]="emptyText(k)" [hint]="hint(k)" />
                }
              </section>
            }
            <section class="report-grid" aria-label="Báo cáo kỳ">
              @for (r of d.reports; track r.id) {
                <app-report-card [report]="r" [compareLabel]="d.compareLabel" [formula]="formulaOf(r)" [source]="periodSource()"
                  [direction]="directionOf(r)" [loading]="loading()" />
              }
            </section>
          }
        }
      }
    </app-page-state>
  `,
  styles: `
    :host { display: block; }
    .ops-kpis { margin-top: var(--gap); grid-template-columns: repeat(auto-fit, minmax(min(100%, 220px), 1fr)); }
    app-vessel-list + .ops-kpis { margin-top: var(--gap); }
    .ops-kpis:first-child { margin-top: 0; }
    .ops-block { margin-top: var(--gap); }
    .brief { margin-bottom: var(--gap); padding: 14px 16px; }
    .brief__label { margin: 0 0 4px; font-size: 13px; font-weight: 500; color: var(--text-3); }
    .brief__text { margin: 0; font-size: 16px; line-height: 1.55; color: var(--text-1); text-wrap: pretty; }
    :host-context(html.tv) .brief { display: none; }
    /*
     * Chế độ TV (20.6): một lưới 15 cột cho cả màn Hiện tại. Hàng 1 tàu (10 cột) cạnh bảng xe (5 cột); hàng 2 KPI;
     * hàng 3 các thẻ so sánh và bãi, mỗi thẻ 3 cột (5 thẻ một hàng). Ngoài TV các khối bọc không ảnh hưởng bố cục.
     */
    .ops-mid { display: contents; }
    :host-context(html.tv) .ops-now { display: grid; grid-template-columns: repeat(15, minmax(0, 1fr)); grid-auto-flow: row dense; gap: var(--gap); align-items: start; }
    :host-context(html.tv) .ops-now > *, :host-context(html.tv) .ops-now .ops-mid > *, :host-context(html.tv) .ops-now .ops-grid-3 > *,
      :host-context(html.tv) .ops-now .ops-compare > * { margin-top: 0; grid-column: span 3; }
    :host-context(html.tv) .ops-now .ops-mid, :host-context(html.tv) .ops-now .ops-compare, :host-context(html.tv) .ops-now .ops-grid-3 { display: contents; }
    :host-context(html.tv) .ops-now > app-vessel-list, :host-context(html.tv) .ops-now > .ops-kpis { grid-column: 1 / -1; }
    :host-context(html.tv) .ops-now--trucks > app-vessel-list { grid-column: span 10; }
    :host-context(html.tv) .ops-now .ops-mid > app-trucks-table { grid-column: span 5; grid-row: 1; }
    .ops-grid-3 { display: grid; gap: var(--gap); margin-top: var(--gap); grid-template-columns: repeat(auto-fit, minmax(min(100%, 340px), 1fr)); }
    .ops-empty { display: grid; gap: 4px; }
    .ops-empty__title { margin: 0; font-size: 15px; font-weight: 600; }
    .ops-empty__text { margin: 0; font-size: 14px; color: var(--text-2); }
  `,
})
export class OpsPage {
  readonly module = input.required<OpsModule>();
  readonly mode = input.required<OpsMode>();

  private readonly state = inject(DashboardState);
  private readonly auth = inject(AuthService);
  protected readonly tv = inject(TvMode);

  protected readonly tab = computed(() => opsTab(this.module(), this.mode()));
  protected readonly title = computed(() => (this.module() === 'opc' ? 'Container' : 'RoRo'));
  protected readonly unit = computed(() => (this.module() === 'opc' ? 'cont' : 'xe'));
  protected readonly rateUnit = computed(() => (this.module() === 'opc' ? 'moves/h' : 'xe/h'));
  protected readonly vesselTitle = computed(() => 'Các tàu đang khai thác tại cầu');

  protected readonly nowText = computed(() => {
    const d = this.live();
    return d && !this.loading() ? liveSummary(d) : '';
  });
  protected readonly periodText = computed(() => {
    const d = this.dash.data();
    return d ? opsPeriodSummary(d) : '';
  });
  protected readonly lead = computed(() => leadLayout(this.dash.data()?.kpis.map(k => k.code) ?? []));
  protected readonly leadFr = computed(() => { const l = this.lead(); return l ? `${l.leadFr}fr` : null; });

  // ----- Định kỳ: cùng nguồn và bộ lọc kỳ trên URL như mọi màn (mục 15) -----
  protected readonly dash = this.state.dashboard(computed(() => (this.mode() === 'period' ? this.tab() : null)));

  // ----- Hiện tại: không có tham số kỳ (20.4) -----
  private readonly liveResource = httpResource<LiveDto>(() => (this.mode() === 'now' ? `/api/live/${this.tab()}` : undefined));
  /** Giữ số cũ trong lúc tự tải lại hoặc khi mất mạng; 401/403 thì xoá ngay. Đổi module thì không giữ số module cũ. */
  protected readonly live = linkedSignal<{ value: LiveDto | undefined; drop: boolean; tab: string }, LiveDto | undefined>({
    source: () => ({
      value: this.liveResource.hasValue() ? this.liveResource.value() : undefined,
      drop: dropsData(this.liveResource.error()),
      tab: this.tab(),
    }),
    computation: (next, previous) =>
      next.drop ? undefined : (next.value ?? (previous && previous.source.tab === next.tab ? previous.value : undefined)),
  });
  private readonly liveLoad: LoadState = {
    isLoading: this.liveResource.isLoading,
    error: this.liveResource.error,
    reload: () => this.liveResource.reload(),
  };

  protected readonly load: LoadState = {
    isLoading: computed(() => (this.mode() === 'now' ? this.liveLoad.isLoading() : this.dash.resource.isLoading())),
    error: computed(() => (this.mode() === 'now' ? this.liveLoad.error() : this.dash.resource.error())),
    reload: () => (this.mode() === 'now' ? this.liveLoad.reload() : this.dash.resource.reload()),
  };

  protected readonly hasData = computed(() => (this.mode() === 'now' ? !!this.live() : !!this.dash.data()));
  /** Đang tải lần đầu hoặc sau đổi kỳ: khối hiện khung xương. Tự tải lại 5 phút (đã có số) thì giữ số, chỉ hiện dòng "Đang cập nhật". */
  protected readonly loading = computed(() => {
    if (this.load.error()) return false;
    if (this.mode() === 'now') return this.liveResource.isLoading() && !this.live();
    return this.dash.resource.isLoading();
  });

  protected readonly periodLabel = computed(() => (this.mode() === 'period' ? (this.dash.data()?.period.label ?? null) : null));
  protected readonly syncLine = computed(() => {
    if (this.mode() === 'now') {
      const d = this.live();
      return d ? asOfText(d.asOf) : null;
    }
    const d = this.dash.data();
    return d ? lastSyncText(d.lastSyncAt) : null;
  });
  protected readonly liveSource = computed(() => `Hệ thống TOS · ${asOfText(this.live()?.asOf ?? null).toLowerCase()}`);
  protected readonly periodSource = computed(() => {
    const d = this.dash.data();
    return d ? exportSourceText(d) : '';
  });

  protected readonly liveEmpty = computed(() => {
    const d = this.live();
    return !!d && liveIsEmpty(d);
  });
  protected readonly periodEmpty = computed(() => {
    const d = this.dash.data();
    return !!d && periodIsEmpty(d);
  });

  /**
   * Từ hai thẻ so sánh hiện tại và bình quân trở lên (Container): một hàng riêng ngay dưới chỉ tiêu. Chỉ một thẻ
   * (Ô tô): xếp chung hàng với các thẻ bãi, như bố cục ĐHKT.
   */
  private readonly compareAll = computed(() => (this.live()?.reports ?? []).filter(r => r.id.startsWith(`${this.module()}_now_compare`)));
  protected readonly compare = computed(() => (this.compareAll().length > 1 ? this.compareAll() : []));
  protected readonly others = computed(() => {
    const rest = (this.live()?.reports ?? []).filter(r => !r.id.startsWith(`${this.module()}_now_compare`));
    return this.compare().length ? rest : [...rest, ...this.compareAll()];
  });

  constructor() {
    // Tự tải lại mỗi 5 phút: chế độ Hiện tại luôn, chế độ Định kỳ khi bật TV (20.4, 20.6).
    effect(onCleanup => {
      const now = this.mode() === 'now';
      if (!now && !this.tv.on()) return;
      const id = setInterval(() => (now ? this.liveResource.reload() : this.dash.resource.reload()), AUTO_RELOAD_MS);
      onCleanup(() => clearInterval(id));
    });
  }

  /** Người sửa được kế hoạch và định mức thì dòng "Chưa nhập định mức" kèm link tới màn nhập. */
  protected readonly targetLink = computed(() => (canEditTargets(this.auth.me()) ? '/' + TARGETS_PAGE.path : null));

  protected can(code: string): boolean {
    return hasPermission(this.auth.me(), `${this.module()}.${code}`);
  }

  protected emptyText(k: KpiValue): string | null {
    return PLAN_KPIS.has(k.code) ? 'Chưa nhập kế hoạch' : this.mode() === 'now' ? 'Chưa có số liệu lúc này' : null;
  }

  protected hint(k: KpiValue): string | null {
    return NORM_KPIS.has(k.code) && k.target == null ? 'Chưa nhập định mức' : null;
  }

  private kpiOf(r: Report): KpiValue | undefined {
    const kpis = this.mode() === 'now' ? this.live()?.kpis : this.dash.data()?.kpis;
    return r.kpiCode ? kpis?.find(k => k.code === r.kpiCode) : undefined;
  }

  protected formulaOf(r: Report): string | null {
    return this.kpiOf(r)?.formula ?? null;
  }

  protected directionOf(r: Report): Direction | null {
    return this.kpiOf(r)?.direction ?? null;
  }
}
