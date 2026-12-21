import { ChangeDetectionStrategy, Component, Signal, computed, inject, input } from '@angular/core';
import { AuthService } from '../core/auth';
import { errorKind, retryAfterText, toProblem } from '../core/auth-rules';
import { DashboardState } from '../core/dashboard-state';
import { formatDate } from '../core/format';
import { Icon } from './icon';
import { PrintService } from './print';

/** Phần tối thiểu của 1 resource mà khung trang cần. */
export interface LoadState {
  isLoading: Signal<boolean>;
  error: Signal<unknown>;
  reload(): unknown;
}

/**
 * Khung trang xử lý đủ các trạng thái:
 * - đang tải lần đầu: khung xương giữ chỗ, không nhảy layout;
 * - lỗi khi chưa có dữ liệu: thông báo và nút thử lại;
 * - có dữ liệu: đổi bộ lọc thì từng khối hiện khung xương (cha truyền `loading`) tới khi có dữ liệu mới;
 * - lỗi mạng/5xx khi đang có dữ liệu cũ: dữ liệu cũ vẫn mờ, banner nói rõ đó là số của kỳ nào, kèm nút thử lại;
 * - 4xx khác: báo title của server, không có nút thử lại, không nói chuyện kết nối;
 * - 401/403: không hiện nội dung, không có nút thử lại; interceptor chuyển trang.
 */
@Component({
  selector: 'app-page-state',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head">
      <h1>{{ title() }}</h1>
      @if (hasData() && periodLabel()) { <span class="page-head__period">{{ periodLabel() }}</span> }
      @if (refreshing()) { <span class="page-head__busy" role="status"><span class="spinner" aria-hidden="true"></span>{{ busyLabel() ?? 'Đang tải số liệu ' + pendingLabel() }}…</span> }
      @if (meta(); as m) {
        <span class="page-head__meta">
          @if (syncLine(); as s) { <span>{{ s }}</span> }
          @if (showDataEnd()) { <span>Số liệu đến {{ asOf(m.dataEnd) }}</span> }
        </span>
      }
      <p class="print-only print-line">
        @if (compareLabel(); as c) { <span>So với: {{ c }}</span> }
        <span>Người in: {{ printer() }}</span>
        <span>In lúc: <span class="print-time"></span></span>
      </p>
    </div>

    @if (blocked(); as b) {
      <!-- 401/403: không hiện số cũ, không có nút Thử lại (VAN_DIJK R1). Interceptor lo điều hướng. -->
      <div class="card error-box error-box--blocked" role="alert">
        <app-icon name="lock" [size]="22" />
        <div><b>{{ b.title }}</b><p>{{ b.text }}</p></div>
      </div>
    } @else if (error() && hasData()) {
      <div class="card error-box error-box--stale" role="alert">
        <app-icon name="critical" [size]="22" />
        <div>
          <b>Không tải được số liệu của kỳ vừa chọn</b>
          @if (tooFast(); as t) {
            <p>{{ t }} Số liệu bên dưới (làm mờ) vẫn là của {{ periodLabel() || 'kỳ trước' }}.</p>
          } @else if (retryable()) {
            <p>Số liệu bên dưới (làm mờ) vẫn là của {{ periodLabel() || 'kỳ trước' }}. Thử lại, hoặc chọn kỳ khác.</p>
          } @else {
            <p>{{ serverTitle() }} Số liệu bên dưới (làm mờ) vẫn là của {{ periodLabel() || 'kỳ trước' }}. Chọn kỳ khác trên thanh lọc.</p>
          }
        </div>
        @if (retryable()) {
          <button type="button" class="btn" (click)="resource().reload()"><app-icon name="refresh" [size]="16" />Thử lại</button>
        }
      </div>
    }

    @if (blocked()) {
      <!-- Đã báo ở trên, không hiện nội dung. -->
    } @else if (error() && !hasData()) {
      <div class="card error-box" role="alert">
        <app-icon name="critical" [size]="22" />
        <div>
          <b>Không tải được dữ liệu</b>
          @if (tooFast(); as t) {
            <p>{{ t }}</p>
          } @else if (retryable()) {
            <p>Kiểm tra kết nối tới máy chủ báo cáo rồi thử lại.</p>
          } @else {
            <p>{{ serverTitle() }} Chọn kỳ khác trên thanh lọc, hoặc mở màn khác.</p>
          }
        </div>
        @if (retryable()) {
          <button type="button" class="btn" (click)="resource().reload()"><app-icon name="refresh" [size]="16" />Thử lại</button>
        }
      </div>
    } @else if (!hasData()) {
      <div class="skeleton" aria-busy="true" aria-label="Đang tải dữ liệu">
        <div class="kpi-grid">@for (i of placeholders; track i) { <div class="skeleton__tile"></div> }</div>
        <div class="report-grid"><div class="skeleton__card"></div><div class="skeleton__card"></div></div>
      </div>
    } @else {
      <!-- Đổi kỳ: từng khối tự hiện khung xương (input loading); chỉ làm mờ khi tải lỗi và đang giữ số cũ. -->
      <div class="page-body" [class.stale]="!!error()" [attr.aria-busy]="refreshing()">
        @if (refreshing()) { <div class="loading-bar" aria-hidden="true"></div> }
        <ng-content />
      </div>
    }
  `,
})
export class PageState {
  readonly resource = input.required<LoadState>();
  readonly hasData = input.required<boolean>();
  readonly title = input('');
  /** Nhãn kỳ của dữ liệu ĐANG hiển thị, lấy từ response (không phải kỳ đang chọn trên bộ lọc). */
  readonly periodLabel = input<string | null>(null);
  /** "Cập nhật lúc …" hoặc "Chưa đồng bộ": chỉ màn đọc số TOS (Tổng quan, Sản lượng) truyền vào. */
  readonly syncLine = input<string | null>(null);
  /** Câu thay cho "Đang tải số liệu <kỳ>" khi màn không theo kỳ (Điều hành, Hiện tại: "Đang cập nhật số liệu"). */
  readonly busyLabel = input<string | null>(null);
  /** Dòng "Số liệu đến <ngày>": tắt ở chế độ Hiện tại (đã có "Số liệu lúc HH:mm dd/MM"). */
  readonly showDataEnd = input(true);
  /** Nhãn so sánh của response (`compareLabel`), ghi trên đầu trang in. */
  readonly compareLabel = input<string | null>(null);

  /** Không còn nút in cả màn (user 18/12: chỉ in từng báo cáo); vẫn tạo service để Ctrl+P có giờ in, người in. */
  protected readonly print = inject(PrintService);
  private readonly auth = inject(AuthService);
  protected readonly printer = computed(() => {
    const me = this.auth.me();
    return me ? `${me.fullName} (${me.userName})` : '';
  });

  protected readonly placeholders = [1, 2, 3, 4, 5, 6];
  private readonly state = inject(DashboardState);
  /** "Số liệu đến" và "Dữ liệu mô phỏng" ở hàng tiêu đề trang, để topbar gọn một hàng (góp ý CR7, mẫu bố cục ở báo cáo UX mục 3). */
  protected readonly meta = computed(() => (this.state.meta.hasValue() ? this.state.meta.value() : undefined));
  protected readonly asOf = formatDate;
  protected readonly refreshing = computed(() => this.hasData() && this.resource().isLoading());
  /** Kỳ đang được tải (lấy từ bộ lọc), để người xem biết số đang hiện là kỳ cũ. */
  protected readonly pendingLabel = computed(() => this.state.selectionLabel());
  protected readonly error = computed(() => this.resource().error());
  private readonly problem = computed(() => (this.error() ? toProblem(this.error()) : null));
  private readonly kind = computed(() => {
    const p = this.problem();
    return p ? errorKind(p) : null;
  });
  /** Chỉ lỗi mạng, 5xx (và 408, 429) mới có nút Thử lại; 4xx khác thử lại cũng ra cùng kết quả. */
  protected readonly retryable = computed(() => this.kind() === 'unavailable');
  /** 429 `rate_limited`: không phải lỗi mạng (thông tin backend gửi CR7). */
  protected readonly tooFast = computed(() => {
    const p = this.problem();
    if (p?.status !== 429) return null;
    const wait = retryAfterText(p.retryAfterSeconds);
    return wait ? `Bạn thao tác quá nhanh, ${wait.charAt(0).toLowerCase()}${wait.slice(1)}` : 'Bạn thao tác quá nhanh, thử lại sau ít giây.';
  });
  protected readonly serverTitle = computed(() => {
    const t = this.problem()?.title;
    return t ? (/[.!?…]$/.test(t) ? t : t + '.') : 'Máy chủ từ chối yêu cầu.';
  });
  /** 401/403: ẩn nội dung kể cả khi trang vẫn báo còn dữ liệu. */
  protected readonly blocked = computed(() => {
    switch (this.kind()) {
      case 'forbidden':
        return {
          title: 'Bạn không có quyền xem màn này',
          text: 'Quyền của tài khoản có thể vừa thay đổi. Chọn màn khác trên thanh điều hướng.',
        };
      case 'unauthenticated':
        return { title: 'Phiên làm việc đã hết hạn', text: 'Đang chuyển tới trang đăng nhập…' };
      case 'must_change':
        return { title: 'Cần đổi mật khẩu trước', text: 'Đang chuyển tới trang đổi mật khẩu…' };
      default:
        return null;
    }
  });
}
