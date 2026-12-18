import { httpResource } from '@angular/common/http';
import { Injectable, Signal, computed, effect, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';
import { errorKind, toProblem } from './auth-rules';
import { CompareMode, Dashboard, Meta, PeriodType, TabId } from './models';
import {
  ALL_PERIOD_TYPES, DataRange, PeriodOption, PeriodSel, compareModesFor, effectiveCompare, periodOptions, periodParams, periodUrl,
  resolvePeriod, selectionLabel,
} from './period-rules';

export type { PeriodOption } from './period-rules';

/** Lỗi không được giữ số cũ: hết phiên (401) hoặc thiếu quyền (403). */
function dropsData(error: unknown): boolean {
  if (!error) return false;
  const kind = errorKind(toProblem(error));
  return kind === 'unauthenticated' || kind === 'forbidden' || kind === 'must_change';
}

/**
 * Bộ lọc dùng chung cho mọi màn hình. Nguồn sự thật là query string của URL
 * (?period=month&year=2026&index=11, ?period=day&date=…, ?period=custom&from=…&to=…, &compare=prev) → chia sẻ link là
 * mở đúng kỳ đang xem.
 */
@Injectable({ providedIn: 'root' })
export class DashboardState {
  private readonly router = inject(Router);

  readonly meta = httpResource<Meta>(() => '/api/meta');

  /** Tăng mỗi lần cần tải lại số của màn đang xem (sau một lần đồng bộ TOS, contract 12.1). */
  private readonly reloadTick = signal(0);

  /** Tải lại meta (`lastSyncAt`, `dataEnd`) và số của mọi màn đang mở. Giữ số cũ hiện mờ trong lúc tải. */
  reloadAll(): void {
    this.meta.reload();
    this.reloadTick.update(n => n + 1);
  }

  private readonly query = toSignal(
    this.router.events.pipe(
      filter(e => e instanceof NavigationEnd),
      map(() => this.router.parseUrl(this.router.url).queryParamMap),
    ),
    { initialValue: this.router.parseUrl(this.router.url).queryParamMap },
  );

  /** Khoảng ngày có dữ liệu (contract mục 8). */
  readonly range = computed<DataRange | null>(() => {
    const m = this.meta.hasValue() ? this.meta.value() : undefined;
    return m?.dataStart && m.dataEnd ? { dataStart: m.dataStart, dataEnd: m.dataEnd } : null;
  });

  /** Kiểu kỳ API nhận (contract 15.5), theo thứ tự của meta; thiếu thì dùng danh sách mặc định. */
  readonly periodTypes = computed<PeriodType[]>(() => {
    const list = this.meta.hasValue() ? this.meta.value().periodTypes : undefined;
    return (list ?? ALL_PERIOD_TYPES).filter(t => ALL_PERIOD_TYPES.includes(t));
  });

  readonly maxCustomDays = computed(() => (this.meta.hasValue() ? this.meta.value().maxCustomDays : undefined) ?? 366);

  /** Kỳ đang chọn; null khi chưa có meta. */
  readonly selection = computed<PeriodSel | null>(() => {
    const range = this.range();
    return range ? resolvePeriod(this.query(), range) : null;
  });

  readonly periodType = computed<PeriodType>(() => this.selection()?.type ?? 'month');

  /** Danh sách kỳ cho kiểu chọn theo danh sách (tháng, quý, năm, tuần), mới nhất trước. */
  readonly options = computed<PeriodOption[]>(() => {
    const range = this.range();
    const type = this.periodType();
    if (!range || (type !== 'month' && type !== 'quarter' && type !== 'year' && type !== 'week')) return [];
    return periodOptions(type, range);
  });

  /** Kỳ theo danh sách đang chọn (tháng, quý, năm, tuần). */
  readonly selected = computed<PeriodOption | null>(() => {
    const sel = this.selection();
    if (!sel || !('index' in sel)) return null;
    return this.options().find(o => o.year === sel.year && o.index === sel.index) ?? null;
  });

  /** Nhãn kỳ đang chọn, cho dòng "Đang tải số liệu …". */
  readonly selectionLabel = computed(() => {
    const sel = this.selection();
    return sel ? selectionLabel(sel) : '';
  });

  /** Kiểu so sánh được chọn trên bộ lọc (contract 15.2). */
  readonly compareModes = computed<CompareMode[]>(() => {
    const modes = this.meta.hasValue() ? this.meta.value().compareModes : undefined;
    return compareModesFor(this.periodType(), modes ?? ['prev', 'yoy']);
  });
  readonly compare = computed<CompareMode>(() => effectiveCompare(this.periodType(), this.query().get('compare')));

  /** Lỗi 400 theo trường của kỳ đang chọn (`errors.date`, `from`, `to`…), hiện cạnh ô trên bộ lọc. */
  readonly fieldErrors = signal<Record<string, string>>({});

  setPeriodType(type: PeriodType): void {
    const range = this.range();
    if (!range) return;
    this.navigate(periodUrl(resolvePeriod({ get: k => (k === 'period' ? type : null) }, range)));
  }

  setSelection(sel: PeriodSel): void {
    this.navigate(periodUrl(sel));
  }

  /** Kỳ theo danh sách: giá trị "năm-số thứ tự" của ô chọn. */
  setPeriod(value: string): void {
    const type = this.periodType();
    if (type !== 'month' && type !== 'quarter' && type !== 'year' && type !== 'week') return;
    const [year, index] = value.split('-').map(Number);
    this.setSelection({ type, year, index });
  }

  setCompare(mode: CompareMode): void {
    this.navigate({ compare: mode === 'yoy' ? null : mode });
  }

  /** Đổi kỳ và kiểu so sánh trong một lần điều hướng (bảng chọn kỳ trên điện thoại, áp khi bấm "Áp dụng"). */
  apply(sel: PeriodSel, compare: CompareMode): void {
    this.navigate({ ...periodUrl(sel), compare: effectiveCompare(sel.type, compare) === 'prev' ? 'prev' : null });
  }

  /** Áp một bộ lọc đã lưu (contract 17.1): chỉ đổi các khoá kỳ, so sánh trên URL, giữ màn đang xem. */
  applyQuery(changes: Record<string, string | number | null>): void {
    this.navigate(changes);
  }

  /**
   * Dữ liệu 1 tab theo bộ lọc hiện tại. Khi đổi bộ lọc, giữ dữ liệu cũ hiển thị mờ cho tới khi có dữ liệu mới.
   * Nếu tải lỗi mạng hoặc 5xx: dữ liệu cũ vẫn hiển thị mờ, còn PageState báo lỗi và cho thử lại, để số của kỳ cũ
   * không bị tưởng là số của kỳ mới. Gặp 401 hoặc 403 thì xoá số cũ, interceptor lo điều hướng.
   * Trạng thái tải gộp cả /api/meta: meta lỗi thì báo lỗi và thử lại meta, thay vì kẹt mãi ở khung xương.
   */
  dashboard(tab: Signal<TabId | null>) {
    const resource = httpResource<Dashboard>(() => {
      const sel = this.selection();
      const t = tab();
      // Tab null: chưa cần số của tab này (màn Yêu thích chỉ gọi tab có báo cáo yêu thích, contract 17.3).
      if (!sel || !t) return undefined;
      return { url: `/api/dashboard/${t}`, params: periodParams(sel, this.compare()) };
    });
    // 400 theo trường: đưa lên bộ lọc để hiện cạnh ô (contract 15.1). Có số mới hoặc lỗi khác thì xoá.
    effect(() => {
      const err = resource.error();
      const p = err ? toProblem(err) : null;
      const errors = p?.status === 400 ? Object.fromEntries(Object.entries(p.errors).map(([k, v]) => [k, v[0]])) : {};
      if (!resource.isLoading()) this.fieldErrors.set(errors);
    });
    const startTick = this.reloadTick();
    effect(() => {
      if (this.reloadTick() !== startTick) resource.reload();
    });
    // 401/403: xoá số cũ ngay (VAN_DIJK R1). Không giữ số kỳ trước dưới lớp mờ như khi mất mạng,
    // vì người xem có thể vừa mất quyền với chính số đó.
    const data = linkedSignal<{ value: Dashboard | undefined; drop: boolean }, Dashboard | undefined>({
      source: () => ({
        value: resource.hasValue() ? resource.value() : undefined,
        drop: dropsData(resource.error()) || dropsData(this.meta.error()),
      }),
      computation: (next, previous) => (next.drop ? undefined : (next.value ?? previous?.value)),
    });
    const load = {
      isLoading: computed(() => this.meta.isLoading() || resource.isLoading()),
      error: computed(() => this.meta.error() ?? resource.error()),
      reload: () => (this.meta.error() ? this.meta.reload() : resource.reload()),
    };
    return { resource: load, data };
  }

  private navigate(changes: Record<string, string | number | null>): void {
    const tree = this.router.parseUrl(this.router.url);
    const params: Record<string, string | number> = { ...tree.queryParams };
    for (const [key, value] of Object.entries(changes)) {
      if (value === null) delete params[key];
      else params[key] = value;
    }
    tree.queryParams = params;
    void this.router.navigateByUrl(tree);
  }
}
