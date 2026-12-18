import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DateInput } from '../../shared/date-input';
import { Icon, IconName } from '../../shared/icon';
import { MultiSelect } from '../../shared/multi-select';
import { MsGroup, parseSelection, serializeSelection } from '../../shared/multi-select-rules';
import { Pager } from '../../shared/pager';
import { DEFAULT_PAGE_SIZE, parsePaging } from '../../shared/pager-rules';
import { AdminApi, loadError } from './admin-api';
import { LOGIN_RESULT_LABELS, LoginHistoryEntry, LoginHistoryQuery, LoginResult } from './admin.models';
import { DATE_RE, PRESET_DAYS, RangePreset, addDays, dayHeading, displayDay, spanDays, vnDay, vnTime } from './audit-time';
import { RESULT_ICON, RESULT_TONE } from './login-history-view';
import { UaText, describeUserAgent } from './user-agent';

const MAX_DAYS = 366;

const RESULT_TREE: MsGroup[] = [
  { label: 'Mọi kết quả', options: (Object.keys(LOGIN_RESULT_LABELS) as LoginResult[]).map(r => ({ value: r, label: LOGIN_RESULT_LABELS[r] })) },
];

interface Filters {
  preset: RangePreset | null;
  from: string;
  to: string;
  user: string;
  result: string;
  page: number;
  pageSize: number;
}

/** Lịch sử đăng nhập (contract v1.16 mục 18.2). Cần quyền admin:audit. Bộ lọc nằm trên URL như màn Nhật ký. */
@Component({
  selector: 'app-admin-login-history-page',
  imports: [DateInput, Icon, MultiSelect, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-history-page.html',
  styleUrls: ['./admin-shared.scss', './audit-page.scss', './login-history-page.scss'],
})
export class AdminLoginHistoryPage {
  private readonly api = inject(AdminApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly groups = RESULT_TREE;
  protected readonly presets: { id: RangePreset; label: string }[] = [
    { id: 'today', label: 'Hôm nay' },
    { id: '7d', label: '7 ngày' },
    { id: '30d', label: '30 ngày' },
  ];
  protected readonly displayDay = displayDay;
  protected readonly minFrom = computed(() => addDays(this.filters().to, 1 - MAX_DAYS));
  protected readonly maxTo = computed(() => addDays(this.filters().from, MAX_DAYS - 1));

  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  private readonly today = vnDay();

  protected readonly filters = computed<Filters>(() => {
    const q = this.params();
    const from = q.get('from') ?? '';
    const to = q.get('to') ?? '';
    const { page, pageSize } = parsePaging(q.get('page'), q.get('size'), DEFAULT_PAGE_SIZE);
    // Chỉ giữ 4 giá trị contract biết; giá trị lạ trên URL bị bỏ (server trả 400 errors.result).
    const known = new Set(RESULT_TREE[0].options.map(o => o.value));
    const picked = new Set([...parseSelection(q.get('result'), RESULT_TREE)].filter(v => known.has(v)));
    const base = { user: q.get('user') ?? '', result: serializeSelection(picked, RESULT_TREE), page, pageSize };
    if (DATE_RE.test(from) && DATE_RE.test(to)) return { preset: null, from, to, ...base };
    const r = q.get('range');
    const preset: RangePreset = r === 'today' || r === '30d' ? r : '7d';
    return { preset, from: addDays(this.today, 1 - PRESET_DAYS[preset]), to: this.today, ...base };
  });

  protected readonly rangeError = computed(() => {
    const f = this.filters();
    if (f.from > f.to) return 'Ngày bắt đầu phải trước hoặc trùng ngày kết thúc.';
    if (spanDays(f.from, f.to) > MAX_DAYS) return `Khoảng ngày tối đa ${MAX_DAYS} ngày. Hãy thu hẹp khoảng thời gian.`;
    return null;
  });

  private readonly query = computed<LoginHistoryQuery | undefined>(() => {
    const f = this.filters();
    if (this.rangeError()) return undefined;
    return { from: f.from, to: f.to, user: f.user.trim(), result: f.result, page: f.page, pageSize: f.pageSize };
  });

  protected readonly history = this.api.loginHistoryResource(() => this.query());
  protected readonly loadFailure = computed(() => {
    const err = this.history.error();
    return err ? loadError(err) : null;
  });
  protected readonly result = computed(() => (this.history.hasValue() ? this.history.value() : null));
  protected readonly total = computed(() => this.result()?.total ?? 0);

  protected readonly days = computed(() => {
    const out: { day: string; heading: string; rows: (LoginHistoryEntry & { time: string; label: string; tone: string; icon: IconName | null; ua: UaText })[] }[] = [];
    for (const it of this.result()?.items ?? []) {
      const day = vnDay(new Date(it.at));
      let g = out[out.length - 1];
      if (!g || g.day !== day) out.push((g = { day, heading: dayHeading(day, this.today), rows: [] }));
      g.rows.push({
        ...it,
        time: vnTime(it.at),
        label: LOGIN_RESULT_LABELS[it.result] ?? it.result,
        tone: RESULT_TONE[it.result] ?? 'none',
        icon: RESULT_ICON[it.result] ?? null,
        ua: describeUserAgent(it.userAgent),
      });
    }
    return out;
  });

  protected readonly skelRows = computed(() => {
    const n = Math.min(20, Math.max(5, this.result()?.items.length ?? 8));
    return Array.from({ length: n }, (_, i) => i);
  });

  protected readonly hasExtraFilters = computed(() => !!(this.filters().user.trim() || this.filters().result));
  protected readonly canWiden = computed(() => spanDays(this.filters().from, this.filters().to) < 30);
  protected readonly rangeLabel = computed(() => {
    const f = this.filters();
    if (f.preset === 'today') return 'hôm nay';
    if (f.preset) return `${PRESET_DAYS[f.preset]} ngày qua`;
    return `từ ${displayDay(f.from)} đến ${displayDay(f.to)}`;
  });

  private typingTimer: ReturnType<typeof setTimeout> | undefined;
  private typing = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.typingTimer));
  }

  protected setPreset(preset: RangePreset): void {
    this.navigate({ range: preset === '7d' ? null : preset, from: null, to: null, page: null });
  }

  protected setDate(which: 'from' | 'to', value: string): void {
    if (!DATE_RE.test(value)) return;
    const f = this.filters();
    const next = { from: f.from, to: f.to, [which]: value };
    this.navigate({ range: null, from: next.from, to: next.to, page: null });
  }

  protected setResult(value: string): void {
    this.navigate({ result: value || null, page: null });
  }

  protected onUserInput(value: string): void {
    clearTimeout(this.typingTimer);
    this.typingTimer = setTimeout(() => this.commitUser(value), 400);
  }

  protected commitUser(value: string): void {
    clearTimeout(this.typingTimer);
    if (value === this.filters().user) return;
    this.navigate({ user: value || null, page: null }, this.typing);
    this.typing = true;
  }

  protected endTyping(value: string): void {
    this.commitUser(value);
    this.typing = false;
  }

  protected widen(): void {
    this.navigate({ range: '30d', from: null, to: null, page: null });
  }

  protected clearFilters(): void {
    this.navigate({ user: null, result: null, page: null });
  }

  /** 400 do tham số lạ trên URL: về mặc định (7 ngày, mọi người, mọi kết quả). */
  protected resetFilters(): void {
    this.navigate({ range: null, from: null, to: null, user: null, result: null, page: null });
  }

  protected goPage(page: number): void {
    this.navigate({ page: page > 1 ? page : null });
    document.getElementById('lh-title')?.focus();
  }

  protected setPageSize(size: number): void {
    this.navigate({ size: size === DEFAULT_PAGE_SIZE ? null : size, page: null });
  }

  private navigate(params: Record<string, string | number | null>, replaceUrl = false): void {
    this.typing = false;
    void this.router.navigate([], { relativeTo: this.route, queryParams: params, queryParamsHandling: 'merge', replaceUrl });
  }
}
