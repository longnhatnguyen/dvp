import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Icon, IconName } from '../../shared/icon';
import { DateInput } from '../../shared/date-input';
import { MultiSelect } from '../../shared/multi-select';
import { MsGroup, parseSelection, serializeSelection } from '../../shared/multi-select-rules';
import { Pager } from '../../shared/pager';
import { DEFAULT_PAGE_SIZE, parsePaging } from '../../shared/pager-rules';
import { AdminApi, loadError } from './admin-api';
import { AUDIT_LABELS, AuditEntry, AuditQuery } from './admin.models';
import { DATE_RE, PRESET_DAYS, RangePreset, addDays, dayHeading, displayDay, spanDays, vnDay, vnTime } from './audit-time';

const PAGE_SIZE = DEFAULT_PAGE_SIZE;
/** Server từ chối khoảng dài hơn 366 ngày (contract mục 7). */
const MAX_DAYS = 366;

/** Sự kiện an ninh: có icon kèm chữ. `alert` thì tô màu vì có thể là dấu hiệu dò mật khẩu. */
const SECURITY: Record<string, { icon: IconName; tone: 'warning' | 'critical' | 'plain' }> = {
  'login.failure': { icon: 'warning', tone: 'warning' },
  'login.locked': { icon: 'lock', tone: 'critical' },
  'password.change_failed': { icon: 'warning', tone: 'warning' },
  'user.disable': { icon: 'lock', tone: 'plain' },
  'user.reset_password': { icon: 'key', tone: 'plain' },
};

/**
 * Cây hành động cho bộ lọc nhiều mục: mỗi mục con là mã thật backend ghi (contract mục 7). Gửi API dạng
 * `action=a,b,c` (khớp đúng). URL cũ dạng tiền tố (`action=login`) vẫn đọc được: bung thành các mục con.
 */
export const ACTION_TREE: MsGroup[] = [
  {
    label: 'Đăng nhập & mật khẩu',
    options: [
      { value: 'login.success', label: 'Đăng nhập thành công' },
      { value: 'login.failure', label: 'Đăng nhập thất bại' },
      { value: 'login.locked', label: 'Tạm khoá do nhập sai' },
      { value: 'logout', label: 'Đăng xuất' },
      { value: 'password.change', label: 'Đổi mật khẩu' },
      { value: 'password.change_failed', label: 'Đổi mật khẩu thất bại' },
    ],
  },
  {
    label: 'Tài khoản',
    options: [
      { value: 'user.create', label: 'Tạo tài khoản' },
      { value: 'user.update', label: 'Sửa tài khoản' },
      { value: 'user.reset_password', label: 'Đặt lại mật khẩu' },
      { value: 'user.disable', label: 'Khoá tài khoản' },
      { value: 'user.enable', label: 'Mở khoá tài khoản' },
    ],
  },
  {
    label: 'Vai trò',
    options: [
      { value: 'role.create', label: 'Tạo vai trò' },
      { value: 'role.update', label: 'Sửa vai trò' },
      { value: 'role.delete', label: 'Xoá vai trò' },
    ],
  },
  {
    label: 'Nhóm người dùng',
    options: [
      { value: 'group.create', label: 'Thêm nhóm' },
      { value: 'group.update', label: 'Sửa nhóm' },
      { value: 'group.delete', label: 'Xoá nhóm' },
    ],
  },
  {
    label: 'Phòng ban và chức vụ',
    options: [
      { value: 'department.create', label: 'Thêm phòng ban' },
      { value: 'department.update', label: 'Sửa phòng ban' },
      { value: 'position.create', label: 'Thêm chức vụ' },
      { value: 'position.update', label: 'Sửa chức vụ' },
    ],
  },
  {
    label: 'Cài đặt bảo mật',
    options: [{ value: 'settings.update', label: 'Sửa cài đặt bảo mật' }],
  },
  {
    label: 'Xem số liệu nhạy cảm',
    options: [
      { value: 'view.workforce', label: 'Xem Nhân sự & Lương' },
      { value: 'view.finance', label: 'Xem Tài chính' },
    ],
  },
  {
    label: 'Dữ liệu',
    options: [
      { value: 'sync.tos', label: 'Đồng bộ TOS' },
      { value: 'vessel.period', label: 'Sửa kỳ ghi nhận chuyến tàu' },
      { value: 'sync.schedule', label: 'Sửa lịch đồng bộ tự động' },
    ],
  },
];

interface Filters {
  preset: RangePreset | null;
  from: string;
  to: string;
  user: string;
  /** Mã hành động đã bung, nối bằng dấu phẩy, theo thứ tự cây; rỗng = mọi hành động. */
  action: string;
  page: number;
  pageSize: number;
}

/**
 * Nhật ký (contract mục 7). Bộ lọc nằm trên URL: mỗi lần đổi là một mục lịch sử, nên nút Back trả lại bộ lọc trước.
 * Gõ tên người dùng thì chỉ tạo một mục lịch sử cho cả lượt gõ.
 */
@Component({
  selector: 'app-admin-audit-page',
  imports: [Icon, RouterLink, DateInput, MultiSelect, Pager],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './audit-page.html',
  styleUrls: ['./admin-shared.scss', './audit-page.scss'],
})
export class AdminAuditPage {
  private readonly api = inject(AdminApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly groups = ACTION_TREE;
  protected readonly presets: { id: RangePreset; label: string }[] = [
    { id: 'today', label: 'Hôm nay' },
    { id: '7d', label: '7 ngày' },
    { id: '30d', label: '30 ngày' },
  ];
  protected readonly displayDay = displayDay;
  /** Giới hạn ô ngày để không chọn được khoảng dài hơn 366 ngày. */
  protected readonly minFrom = computed(() => addDays(this.filters().to, 1 - MAX_DAYS));
  protected readonly maxTo = computed(() => addDays(this.filters().from, MAX_DAYS - 1));

  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  private readonly today = vnDay();

  protected readonly filters = computed<Filters>(() => {
    const q = this.params();
    const from = q.get('from') ?? '';
    const to = q.get('to') ?? '';
    const { page, pageSize } = parsePaging(q.get('page'), q.get('size'), PAGE_SIZE);
    const action = serializeSelection(parseSelection(q.get('action'), ACTION_TREE), ACTION_TREE);
    // Giữ nguyên chuỗi đang gõ (kể cả dấu cách cuối) để ô nhập không bị sửa dưới tay người dùng; trim khi gọi API.
    const base = { user: q.get('user') ?? '', action, page, pageSize };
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

  private readonly query = computed<AuditQuery | undefined>(() => {
    const f = this.filters();
    if (this.rangeError()) return undefined;
    return { from: f.from, to: f.to, user: f.user.trim(), action: f.action, page: f.page, pageSize: f.pageSize };
  });

  protected readonly audit = this.api.auditResource(() => this.query());

  protected readonly loadFailure = computed(() => {
    const err = this.audit.error();
    return err ? loadError(err) : null;
  });

  protected readonly result = computed(() => (this.audit.hasValue() ? this.audit.value() : null));

  /** Gom theo ngày (giờ VN) để đọc lướt; trong ngày chỉ còn giờ. */
  protected readonly days = computed(() => {
    const items = this.result()?.items ?? [];
    const out: { day: string; heading: string; rows: (AuditEntry & { time: string; label: string; sec: (typeof SECURITY)[string] | null })[] }[] = [];
    for (const it of items) {
      const day = vnDay(new Date(it.at));
      let g = out[out.length - 1];
      if (!g || g.day !== day) out.push((g = { day, heading: dayHeading(day, this.today), rows: [] }));
      g.rows.push({ ...it, time: vnTime(it.at), label: AUDIT_LABELS[it.action] ?? it.action, sec: SECURITY[it.action] ?? null });
    }
    return out;
  });

  protected readonly total = computed(() => this.result()?.total ?? 0);
  /** Số dòng khung xương khi đang tải trang khác: bằng số dòng đang hiện (tối thiểu 5, tối đa 20). */
  protected readonly skelRows = computed(() => {
    const n = Math.min(20, Math.max(5, this.result()?.items.length ?? 8));
    return Array.from({ length: n }, (_, i) => i);
  });

  protected readonly hasExtraFilters = computed(() => !!(this.filters().user.trim() || this.filters().action));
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

  protected setAction(value: string): void {
    this.navigate({ action: value || null, page: null });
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
    this.navigate({ user: null, action: null, page: null });
  }

  protected goPage(page: number): void {
    this.navigate({ page: page > 1 ? page : null });
    document.getElementById('audit-title')?.focus();
  }

  protected setPageSize(size: number): void {
    this.navigate({ size: size === PAGE_SIZE ? null : size, page: null });
  }

  private navigate(params: Record<string, string | number | null>, replaceUrl = false): void {
    this.typing = false;
    void this.router.navigate([], { relativeTo: this.route, queryParams: params, queryParamsHandling: 'merge', replaceUrl });
  }
}
