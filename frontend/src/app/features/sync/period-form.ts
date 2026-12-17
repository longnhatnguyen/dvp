import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { toProblem } from '../../core/auth-rules';
import { vnDateTime } from '../../core/data-source';
import { Icon } from '../../shared/icon';
import { AdminDialog } from '../admin/admin-dialog';
import { SyncService } from './sync-api';
import { PeriodField, REASON_MAX, REASON_MIN, VesselVisit, displayMonth, periodChoices, periodFailure, validatePeriod, validateReason } from './sync-rules';

/**
 * Đổi kỳ ghi nhận của một chuyến tàu, hoặc trả về kỳ mặc định (contract 12.3). Một dialog duy nhất, không lồng modal.
 * Kỳ chọn từ danh sách đã giới hạn ±3 tháng quanh kỳ mặc định; lý do bắt buộc 5–500 ký tự, kể cả khi trả về mặc định.
 */
@Component({
  selector: 'app-period-form',
  imports: [AdminDialog, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss'],
  template: `
    <app-admin-dialog #dlg [heading]="'Kỳ ghi nhận chuyến ' + title()" [busy]="busy()" (closed)="closed.emit()">
      <form id="period-form" class="form" novalidate (submit)="$event.preventDefault(); save(false)">
        <dl class="facts">
          <div><dt>Mã chuyến</dt><dd translate="no">{{ visit().shipKey }}</dd></div>
          <div><dt>Rời cầu</dt><dd>{{ visit().atd ? time(visit().atd!) : 'Chưa có giờ rời cầu' }}</dd></div>
          <div><dt>Kỳ mặc định</dt><dd>{{ month(visit().defaultPeriod) }}</dd></div>
          <div><dt>Kỳ đang dùng</dt><dd>{{ month(visit().period) }}@if (visit().isManual) { <span class="muted"> · sửa tay</span> }</dd></div>
        </dl>
        @if (visit().isManual && visit().manualReason) {
          <p class="prev">Lần sửa trước ({{ visit().manualBy }}, {{ visit().manualAt ? time(visit().manualAt!) : '' }}): “{{ visit().manualReason }}”</p>
        }

        <div class="field">
          <label for="pf-period">Ghi nhận vào kỳ</label>
          <select id="pf-period" name="period" class="input" [value]="period()" (change)="setPeriod($any($event.target).value)"
            [attr.aria-invalid]="!!shown().period" aria-describedby="pf-period-hint pf-period-err">
            @for (m of choices(); track m) {
              <option [value]="m" [selected]="m === period()">{{ month(m) }}{{ m === visit().defaultPeriod ? ' (mặc định)' : '' }}</option>
            }
          </select>
          <p class="field__hint" id="pf-period-hint">Thường là tháng tàu làm hàng, hoặc tháng gần kỳ mặc định. Kỳ không hợp lệ sẽ được báo khi lưu.</p>
          @if (shown().period; as e) { <p class="field__error" id="pf-period-err"><app-icon name="critical" [size]="16" />{{ e }}</p> }
        </div>

        <div class="field">
          <label for="pf-reason">Lý do</label>
          <textarea id="pf-reason" name="reason" class="input textarea" rows="3" [attr.maxlength]="max" autofocus
            [value]="reason()" (input)="setReason($any($event.target).value)"
            [attr.aria-invalid]="!!shown().reason" aria-describedby="pf-reason-hint pf-reason-err"></textarea>
          <p class="field__hint" id="pf-reason-hint">Bắt buộc, {{ min }}–{{ max }} ký tự. Ghi vào nhật ký. Đã nhập {{ reason().trim().length }}.</p>
          @if (shown().reason; as e) { <p class="field__error" id="pf-reason-err"><app-icon name="critical" [size]="16" />{{ e }}</p> }
        </div>

        <div aria-live="assertive">
          @if (formError(); as e) { <div class="alert" role="alert"><app-icon name="critical" [size]="18" /><p>{{ e }}</p></div> }
        </div>
      </form>

      <div actions>
        @if (visit().isManual) {
          <button type="button" class="btn reset" [disabled]="busy()" (click)="save(true)">Trả về mặc định ({{ month(visit().defaultPeriod) }})</button>
        }
        <button type="button" class="btn" (click)="dlg.close()" [disabled]="busy()">Huỷ</button>
        <button type="submit" form="period-form" class="btn btn--primary" [disabled]="busy() || unchanged()">
          {{ busy() ? 'Đang lưu…' : 'Lưu kỳ ghi nhận' }}
        </button>
      </div>
    </app-admin-dialog>
  `,
  styles: `
    .form { display: grid; gap: 16px; }
    .facts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px 16px; margin: 0; padding: 12px 14px; border-radius: 10px; background: var(--surface-2); font-size: 13px; }
    .facts dt { color: var(--text-2); }
    .facts dd { margin: 0; font-weight: 600; overflow-wrap: anywhere; }
    .prev { margin: 0; font-size: 13px; color: var(--text-2); overflow-wrap: anywhere; }
    .textarea { min-height: 84px; padding: 8px 12px; resize: vertical; line-height: 1.5; }
    .reset { margin-right: auto; }
    @media (max-width: 480px) { .facts { grid-template-columns: 1fr; } .reset { margin-right: 0; } }
  `,
})
export class PeriodForm {
  readonly visit = input.required<VesselVisit>();
  readonly closed = output<void>();
  readonly saved = output<{ visit: VesselVisit; reset: boolean }>();
  /** 404: chuyến không còn; cha tải lại danh sách. */
  readonly stale = output<void>();

  private readonly sync = inject(SyncService);

  protected readonly min = REASON_MIN;
  protected readonly max = REASON_MAX;
  protected readonly month = displayMonth;
  protected readonly time = vnDateTime;

  protected readonly title = computed(() => {
    const v = this.visit();
    return [v.shipId, v.voyage].filter(Boolean).join(' ') || v.shipKey;
  });
  protected readonly choices = computed(() => periodChoices(this.visit()));
  protected readonly period = linkedSignal(() => this.visit().period);
  protected readonly reason = signal('');
  protected readonly busy = signal(false);
  private readonly submitted = signal(false);
  private readonly serverErrors = signal<Partial<Record<PeriodField, string>>>({});
  protected readonly formError = signal<string | null>(null);

  /** Kỳ đang dùng không đổi: không có gì để lưu (muốn bỏ sửa tay thì dùng nút "Trả về mặc định"). */
  protected readonly unchanged = computed(() => this.period() === this.visit().period);

  private readonly errors = computed<Partial<Record<PeriodField, string>>>(() => {
    const e: Partial<Record<PeriodField, string>> = {};
    const p = validatePeriod(this.period());
    if (p) e.period = p;
    const r = validateReason(this.reason());
    if (r) e.reason = r;
    return e;
  });
  protected readonly shown = computed(() => ({ ...(this.submitted() ? this.errors() : {}), ...this.serverErrors() }));

  protected setPeriod(v: string): void {
    this.period.set(v);
    this.clearServer('period');
  }

  protected setReason(v: string): void {
    this.reason.set(v);
    this.clearServer('reason');
  }

  /** Bỏ hẳn khoá (không gán undefined), để lỗi kiểm ở FE của cùng ô không bị che. */
  private clearServer(f: PeriodField): void {
    if (!(f in this.serverErrors())) return;
    const next = { ...this.serverErrors() };
    delete next[f];
    this.serverErrors.set(next);
  }

  /** `reset`: gửi `period: null` để bỏ sửa tay. Chọn đúng kỳ mặc định ở ô chọn vẫn là sửa tay (giữ lý do và người sửa). */
  protected async save(reset: boolean): Promise<void> {
    if (this.busy()) return;
    this.submitted.set(true);
    this.formError.set(null);
    const e = this.errors();
    if (e.reason || (!reset && e.period)) {
      document.getElementById(e.reason ? 'pf-reason' : 'pf-period')?.focus();
      return;
    }
    this.busy.set(true);
    try {
      const visit = await this.sync.updatePeriod(this.visit().shipKey, reset ? null : this.period(), this.reason());
      this.saved.emit({ visit, reset });
    } catch (err) {
      const f = periodFailure(toProblem(err));
      this.serverErrors.set(f.fields);
      this.formError.set(f.title);
      if (f.fields.reason || f.fields.period) document.getElementById(f.fields.reason ? 'pf-reason' : 'pf-period')?.focus();
      if (f.gone) this.stale.emit();
    } finally {
      this.busy.set(false);
    }
  }
}
