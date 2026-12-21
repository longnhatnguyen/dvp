import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth';
import { DashboardState } from '../../core/dashboard-state';
import { PeriodType } from '../../core/models';
import { PERIOD_LABEL } from '../../core/period-rules';
import { OPS_MODULES, OpsMode, OpsModule, opsTab, tabPath } from '../../core/tabs';
import { TvMode } from '../../core/tv-mode';
import { PeriodPicker } from '../../layout/period-picker';
import { Icon } from '../../shared/icon';

/** FE chỉ đưa 4 kiểu kỳ ở chế độ Định kỳ (contract v1.19 mục 20.3). */
const OPS_PERIODS: readonly PeriodType[] = ['week', 'month', 'quarter', 'year'];

/**
 * Thanh điều khiển của màn Điều hành (contract v1.19 mục 20.6), một hàng:
 * tab module (chỉ module xem được) · công tắc Hiện tại / Định kỳ (chỉ chế độ xem được) · ở Định kỳ: Tuần, Tháng, Quý,
 * Năm và ô chọn kỳ · nút Chế độ TV. Kỳ nằm trên URL như mọi màn (DashboardState), nên chia sẻ link mở đúng kỳ.
 */
@Component({
  selector: 'app-ops-bar',
  imports: [Icon, PeriodPicker, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ob">
      @if (modules().length > 1) {
        <nav class="ob__modules" aria-label="Module điều hành">
          @for (m of modules(); track m.module) {
            <a class="ob__module" [class.active]="m.module === module()" [attr.aria-current]="m.module === module() ? 'page' : null"
              [routerLink]="m.href" queryParamsHandling="preserve">{{ m.label }}</a>
          }
        </nav>
      }

      @if (modes().length) {
        <div class="seg ob__modes" role="group" aria-label="Chế độ xem">
          @for (x of modes(); track x.mode) {
            <a class="ob__mode" [class.active]="x.mode === mode()" [attr.aria-current]="x.mode === mode() ? 'page' : null"
              [routerLink]="x.href" queryParamsHandling="preserve">{{ x.label }}</a>
          }
        </div>
      }

      @if (mode() === 'period') {
        <div class="seg ob__periods" role="group" aria-label="Kiểu kỳ">
          @for (t of periods; track t) {
            <button type="button" [class.active]="state.periodType() === t" [attr.aria-pressed]="state.periodType() === t"
              [disabled]="!state.range()" (click)="state.setPeriodType(t)">{{ label[t] }}</button>
          }
        </div>
        <app-period-picker class="ob__picker" [compact]="tv.on()" />
      }

      <button type="button" class="btn ob__tv" [attr.aria-pressed]="tv.on()" (click)="tv.toggle()"
        [title]="tv.on() ? 'Thoát chế độ TV (Esc)' : 'Toàn màn hình, chữ lớn, tự tải lại mỗi 5 phút'">
        <app-icon [name]="tv.on() ? 'close' : 'expand'" [size]="16" />{{ tv.on() ? 'Thoát chế độ TV' : 'Chế độ TV' }}
      </button>
    </div>
  `,
  styles: `
    :host { display: block; margin: -4px 0 16px; }
    .ob { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 12px; padding-bottom: 12px; box-shadow: inset 0 -1px var(--border); }
    .ob__modules { display: flex; gap: 4px; margin-right: 4px; }
    .ob__module {
      display: inline-flex; align-items: center; min-height: 38px; padding: 0 12px; border-radius: 8px;
      color: var(--text-2); font-size: 14px; font-weight: 500; text-decoration: none; white-space: nowrap;
      &:hover { color: var(--text-1); background: var(--surface-2); }
      &.active { color: var(--text-1); font-weight: 650; background: var(--surface); box-shadow: inset 0 0 0 1px var(--border-strong); }
    }
    /* Liên kết trong nhóm nút phân đoạn: cùng dáng nút của .seg (styles.scss). */
    .ob__mode {
      display: inline-flex; align-items: center; min-height: 30px; padding: 0 12px; border-radius: 7px;
      color: var(--text-2); font-size: 13px; font-weight: 500; text-decoration: none; white-space: nowrap;
      &:hover { color: var(--text-1); }
      &.active { background: var(--surface); color: var(--text-1); font-weight: 600; box-shadow: 0 1px 2px rgba(0, 0, 0, 0.08); }
    }
    @media (pointer: coarse) { .ob__mode, .ob__periods button { min-height: 40px; } }
    .ob__tv { margin-left: auto; min-height: 38px; font-size: 13px; }
    @media (pointer: coarse) { .ob__module, .ob__tv { min-height: 44px; } }
    @media (max-width: 600px) { .ob__tv { display: none; } .ob__picker { flex: 1 1 100%; } }
  `,
})
export class OpsBar {
  readonly module = input.required<OpsModule>();
  readonly mode = input.required<OpsMode>();

  protected readonly state = inject(DashboardState);
  protected readonly tv = inject(TvMode);
  private readonly auth = inject(AuthService);
  protected readonly periods = OPS_PERIODS;
  protected readonly label = PERIOD_LABEL;

  /** Module xem được; link giữ chế độ đang xem nếu module kia cũng xem được chế độ đó. */
  protected readonly modules = computed(() =>
    OPS_MODULES.flatMap(m => {
      const same = opsTab(m.module, this.mode());
      const other = opsTab(m.module, this.mode() === 'now' ? 'period' : 'now');
      const tab = this.auth.canView(same) ? same : this.auth.canView(other) ? other : null;
      return tab ? [{ module: m.module, label: m.label, href: tabPath(tab) }] : [];
    }),
  );

  /** Chế độ xem được của module đang mở; chỉ có một thì vẫn hiện để người xem biết đang ở chế độ nào. */
  protected readonly modes = computed(() =>
    (['now', 'period'] as const)
      .filter(x => this.auth.canView(opsTab(this.module(), x)))
      .map(x => ({ mode: x, label: x === 'now' ? 'Hiện tại (Điều hành ngày)' : 'Định kỳ', href: tabPath(opsTab(this.module(), x)) })),
  );
}
