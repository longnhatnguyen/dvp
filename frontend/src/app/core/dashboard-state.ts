import { httpResource } from '@angular/common/http';
import { Injectable, Signal, computed, effect, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';
import { errorKind, toProblem } from './auth-rules';
import { CompareMode, Dashboard, Meta, PeriodType, TabId } from './models';

export interface PeriodOption {
  value: string; // "2026-11"
  year: number;
  index: number;
  label: string;
}

/** Lỗi không được giữ số cũ: hết phiên (401) hoặc thiếu quyền (403). */
function dropsData(error: unknown): boolean {
  if (!error) return false;
  const kind = errorKind(toProblem(error));
  return kind === 'unauthenticated' || kind === 'forbidden' || kind === 'must_change';
}

const TYPE_LABEL: Record<PeriodType, string> = { month: 'Tháng', quarter: 'Quý', year: 'Năm' };

/**
 * Bộ lọc dùng chung cho mọi màn hình. Nguồn sự thật là query string của URL
 * (?period=month&year=2026&index=11&compare=plan) → chia sẻ link là mở đúng kỳ đang xem.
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

  private readonly dataEnd = computed(() => {
    const end = this.meta.hasValue() ? this.meta.value().dataEnd : undefined;
    return end ? { year: +end.slice(0, 4), month: +end.slice(5, 7) } : null;
  });

  readonly periodType = computed<PeriodType>(() => {
    const p = this.query().get('period');
    return p === 'quarter' || p === 'year' ? p : 'month';
  });

  readonly compare = computed<CompareMode>(() => (this.query().get('compare') === 'yoy' ? 'yoy' : 'plan'));

  /** Danh sách kỳ có dữ liệu, mới nhất trước. */
  readonly options = computed<PeriodOption[]>(() => {
    const meta = this.meta.hasValue() ? this.meta.value() : undefined;
    const end = this.dataEnd();
    if (!meta || !end) return [];
    const start = { year: +meta.dataStart.slice(0, 4), month: +meta.dataStart.slice(5, 7) };
    const type = this.periodType();
    const result: PeriodOption[] = [];
    for (let y = end.year; y >= start.year; y--) {
      const lastIndex =
        type === 'year' ? 1 : type === 'quarter' ? (y === end.year ? Math.ceil(end.month / 3) : 4) : y === end.year ? end.month : 12;
      // Dữ liệu thật có thể bắt đầu giữa năm. Bỏ các tháng/quý trước DataStart, vì API trả 400 cho các kỳ đó.
      const firstIndex = y !== start.year || type === 'year' ? 1 : type === 'quarter' ? Math.ceil(start.month / 3) : start.month;
      for (let i = lastIndex; i >= firstIndex; i--) {
        const partial = y === end.year && ((type === 'year' && end.month !== 12) || (type === 'quarter' && i === Math.ceil(end.month / 3) && end.month % 3 !== 0));
        const label = type === 'year' ? `Năm ${y}` : `${TYPE_LABEL[type]} ${i}/${y}`;
        result.push({ value: `${y}-${i}`, year: y, index: i, label: partial ? `${label} (lũy kế)` : label });
      }
    }
    return result;
  });

  /** Kỳ đang chọn — mặc định là kỳ mới nhất có dữ liệu. */
  readonly selected = computed<PeriodOption | null>(() => {
    const options = this.options();
    if (options.length === 0) return null;
    const q = this.query();
    const year = Number(q.get('year'));
    const index = Number(q.get('index') ?? 1);
    return options.find(o => o.year === year && o.index === (this.periodType() === 'year' ? 1 : index)) ?? options[0];
  });

  setPeriodType(type: PeriodType): void {
    this.navigate({ period: type, year: null, index: null });
  }

  setPeriod(value: string): void {
    const [year, index] = value.split('-');
    this.navigate({ year, index });
  }

  setCompare(mode: CompareMode): void {
    this.navigate({ compare: mode });
  }

  /**
   * Dữ liệu 1 tab theo bộ lọc hiện tại. Khi đổi bộ lọc, giữ dữ liệu cũ hiển thị mờ cho tới khi có dữ liệu mới.
   * Nếu tải lỗi mạng hoặc 5xx: dữ liệu cũ vẫn hiển thị mờ, còn PageState báo lỗi và cho thử lại, để số của kỳ cũ
   * không bị tưởng là số của kỳ mới. Gặp 401 hoặc 403 thì xoá số cũ, interceptor lo điều hướng.
   * Trạng thái tải gộp cả /api/meta: meta lỗi thì báo lỗi và thử lại meta, thay vì kẹt mãi ở khung xương.
   */
  dashboard(tab: Signal<TabId>) {
    const resource = httpResource<Dashboard>(() => {
      const period = this.selected();
      if (!period) return undefined;
      return {
        url: `/api/dashboard/${tab()}`,
        params: { periodType: this.periodType(), year: period.year, index: period.index, compare: this.compare() },
      };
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
