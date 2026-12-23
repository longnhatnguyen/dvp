import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth';
import { DashboardState } from '../../core/dashboard-state';
import { PeriodType } from '../../core/models';
import { PERIOD_LABEL } from '../../core/period-rules';
import { OpsMode, OpsModule, opsTab, tabPath } from '../../core/tabs';
import { TvMode } from '../../core/tv-mode';
import { PeriodPicker } from '../../layout/period-picker';
import { Icon } from '../../shared/icon';

/** FE chỉ đưa 4 kiểu kỳ ở chế độ Định kỳ (contract v1.19 mục 20.3). */
const OPS_PERIODS: readonly PeriodType[] = ['week', 'month', 'quarter', 'year'];

/**
 * Bộ chọn của màn Điều hành, đặt trong thanh trên cùng như bộ lọc của Tổng quan (contract v1.30): công tắc Hiện tại /
 * Định kỳ (chỉ chế độ xem được) · ở Định kỳ: kiểu kỳ và ô chọn kỳ. Module chọn ở menu trái. Kỳ nằm trên URL như mọi
 * màn (DashboardState), nên chia sẻ link mở đúng kỳ.
 */
@Component({
  selector: 'app-ops-bar',
  imports: [Icon, PeriodPicker, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ob">
      @if (modes().length) {
        <div class="seg ob__modes" role="group" aria-label="Chế độ xem">
          @for (x of modes(); track x.mode) {
            <a class="ob__mode" [class.active]="x.mode === mode()" [attr.aria-current]="x.mode === mode() ? 'page' : null"
              [routerLink]="x.href" queryParamsHandling="preserve">{{ x.label }}@if (x.note) {<span class="ob__note">&nbsp;{{ x.note }}</span>}</a>
          }
        </div>
      }

      @if (mode() === 'period') {
        <label class="select">
          <span class="sr-only">Kiểu kỳ</span>
          <select [disabled]="!state.range()" (change)="setType($any($event.target).value)">
            @for (t of periods(); track t) { <option [value]="t" [selected]="state.periodType() === t">{{ label[t] }}</option> }
          </select>
        </label>
        <app-period-picker class="ob__picker" [compact]="tv.on()" />
      }

      @if (showTv) {
        <button type="button" class="btn ob__tv" [attr.aria-pressed]="tv.on()" (click)="tv.toggle()"
          [title]="tv.on() ? 'Thoát chế độ TV (Esc)' : 'Toàn màn hình, chữ lớn, tự tải lại mỗi 5 phút'">
          <app-icon [name]="tv.on() ? 'close' : 'expand'" [size]="16" />{{ tv.on() ? 'Thoát chế độ TV' : 'Chế độ TV' }}
        </button>
      }
    </div>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    .ob { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 12px; }
    /* Liên kết trong nhóm nút phân đoạn: cùng dáng nút của .seg (styles.scss). */
    .ob__mode {
      display: inline-flex; align-items: center; min-height: 30px; padding: 0 12px; border-radius: 7px;
      color: var(--text-2); font-size: 13px; font-weight: 500; text-decoration: none; white-space: nowrap;
      &:hover { color: var(--text-1); }
      &.active { background: var(--surface); color: var(--text-1); font-weight: 600; box-shadow: 0 1px 2px rgba(0, 0, 0, 0.08); }
    }
    @media (pointer: coarse) { .ob__mode { min-height: 40px; } }
    .ob__tv { min-height: 38px; font-size: 13px; }
    @media (pointer: coarse) { .ob__tv { min-height: 44px; } }
    @media (max-width: 600px) { .ob__tv { display: none; } .ob__picker { flex: 1 1 100%; } }
  `,
})
export class OpsBar {
  readonly module = input.required<OpsModule>();
  readonly mode = input.required<OpsMode>();

  protected readonly state = inject(DashboardState);
  protected readonly tv = inject(TvMode);
  /** Nút Chế độ TV tạm ẩn (user chốt 23/12): đổi thành true để mở lại. */
  protected readonly showTv: boolean = false;
  private readonly auth = inject(AuthService);
  /** Kỳ mang sang từ màn khác (Ngày, lũy kế, Tuỳ chọn) vẫn phải có trong ô chọn, nếu không trình duyệt hiện "Tuần". */
  protected readonly periods = computed<readonly PeriodType[]>(() => {
    const now = this.state.periodType();
    return OPS_PERIODS.includes(now) ? OPS_PERIODS : [now, ...OPS_PERIODS];
  });
  protected readonly label = PERIOD_LABEL;

  protected setType(type: string): void {
    const t = OPS_PERIODS.find(p => p === type);
    if (t) this.state.setPeriodType(t);
  }

  /** Chế độ xem được của module đang mở; chỉ có một thì vẫn hiện để người xem biết đang ở chế độ nào. */
  protected readonly modes = computed(() =>
    (['now', 'period'] as const)
      .filter(x => this.auth.canView(opsTab(this.module(), x)))
      .map(x => ({ mode: x, label: x === 'now' ? 'Hiện tại' : 'Định kỳ', note: x === 'now' ? '(Ngày)' : '', href: tabPath(opsTab(this.module(), x)) })),
  );
}
