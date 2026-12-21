import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthService } from '../../core/auth';
import { hasPermission } from '../../core/auth-rules';
import { GateLookup } from './gate-lookup';
import { GateScan } from './gate-scan';
import { GateStatsCard } from './gate-stats';

/** Màn Quản lý vào ra (contract v1.21): mỗi khối hiện theo mã quyền riêng. */
@Component({
  selector: 'app-gate-page',
  imports: [GateScan, GateLookup, GateStatsCard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `:host { display: grid; gap: 16px; container-type: inline-size; }
    .page-head { margin-bottom: 0; }
    .cols { display: grid; gap: 16px; grid-template-columns: minmax(0, 1fr); align-items: start; }
    @container (min-width: 1100px) { .cols--two { grid-template-columns: minmax(0, 5fr) minmax(0, 7fr); } }`,
  template: `
    <div class="page-head"><h1>Quản lý vào ra</h1></div>
    <div class="cols" [class.cols--two]="canScan() && canStats()">
      @if (canScan()) { <app-gate-scan /> }
      @if (canStats()) { <app-gate-stats /> }
    </div>
    @if (canHistory()) { <app-gate-lookup /> }
    @if (!canScan() && !canHistory() && !canStats()) {
      <p class="card">Tài khoản của bạn chưa có quyền ghi lượt, tra cứu hay xem thống kê vào ra.</p>
    }
  `,
})
export class GatePage {
  private readonly me = inject(AuthService).me;
  protected readonly canScan = computed(() => hasPermission(this.me(), 'gate.scan'));
  protected readonly canHistory = computed(() => hasPermission(this.me(), 'gate.gt_history.view'));
  protected readonly canStats = computed(() => hasPermission(this.me(), 'gate.gt_stats.view'));
}
