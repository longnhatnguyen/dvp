import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal } from '@angular/core';
import { toProblem } from '../../core/auth-rules';
import { Icon } from '../../shared/icon';
import { SyncService } from './sync-api';
import {
  DEFAULT_INTERVAL_HOURS, INTERVAL_HOURS, LOOKBACK_DAYS, SyncSchedule, lookbackLabel, nextRunText, scheduleChanged, scheduleFailure,
} from './sync-schedule-rules';

/**
 * Lịch đồng bộ tự động trong ô "Đồng bộ dữ liệu" (contract v1.11 mục 12.5): công tắc, "Mỗi N giờ", "Lần tới", nút Lưu.
 * v1.13: ô "Lấy lại" chọn số ngày lấy lại; áp cả lần bấm tay không chọn "Từ ngày", nên không khoá khi lịch tắt.
 * Bản nháp đi theo lịch đã lưu (`linkedSignal`): lưu xong hay tải lại thì form về đúng số của máy chủ.
 */
@Component({
  selector: 'app-sync-schedule-form',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <form class="auto" novalidate aria-labelledby="auto-title" (submit)="$event.preventDefault(); save()">
      <div class="row">
        <label class="sw">
          <input type="checkbox" role="switch" [checked]="enabled()" [disabled]="!ready() || saving()"
            aria-describedby="auto-next" (change)="setEnabled($any($event.target).checked)" />
          <span id="auto-title">Đồng bộ tự động</span>
        </label>
        <span class="every">
          <label for="auto-hours">Mỗi</label>
          <span class="select select--compact">
            <select id="auto-hours" [disabled]="!ready() || saving() || !enabled()" (change)="setHours(+$any($event.target).value)">
              @for (h of hoursList; track h) { <option [value]="h" [selected]="h === hours()">{{ h }} giờ</option> }
            </select>
          </span>
        </span>
      </div>
      <div class="row row--sub">
        <label for="auto-back">Lấy lại</label>
        <span class="select select--compact">
          <select id="auto-back" [disabled]="!ready() || saving()" (change)="setLookback($any($event.target).value)">
            <option value="" [selected]="lookback() === null">{{ label(null) }}</option>
            @for (d of lookbackList; track d) { <option [value]="d" [selected]="d === lookback()">{{ label(d) }}</option> }
          </select>
        </span>
      </div>
      <div class="foot">
        <p id="auto-next" class="next" [class.next--error]="!!loadFailure()" aria-live="polite">
          @if (loadFailure(); as f) {
            <app-icon name="critical" [size]="14" />{{ f.text }}
            @if (f.retry) { <button type="button" class="btn btn--link retry" (click)="schedule.reload()">Thử lại</button> }
          } @else if (schedule.hasValue()) {
            {{ savedNote() ? 'Đã lưu. ' : '' }}{{ next() }}
          } @else {
            Đang tải lịch…
          }
        </p>
        <!-- aria-disabled, không phải disabled: nút giữ focus khi đang lưu và sau khi lưu xong (Esc vẫn đóng khung). -->
        <button type="submit" class="btn" [attr.aria-disabled]="!dirty() || saving()">{{ saving() ? 'Đang lưu…' : 'Lưu' }}</button>
      </div>
      @if (saveError(); as e) { <p class="field__error" role="alert"><app-icon name="critical" [size]="14" />{{ e }}</p> }
    </form>
  `,
  styles: `
    :host { display: block; }
    .auto { display: grid; gap: 6px; padding: 10px 0 12px; border-block: 1px solid var(--border); }
    .row, .foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
    .sw { display: inline-flex; align-items: center; gap: 8px; font-size: 14px; font-weight: 600; cursor: pointer; }
    .sw input {
      appearance: none; position: relative; flex: none; width: 36px; height: 20px; margin: 0; border-radius: 999px;
      background: var(--border-strong); cursor: pointer; transition: background-color 0.15s;
      &::before {
        content: ''; position: absolute; top: 2px; left: 2px; width: 16px; height: 16px; border-radius: 50%;
        background: #fff; box-shadow: 0 1px 2px rgb(0 0 0 / 0.3); transition: transform 0.15s;
      }
      &:checked { background: var(--check); &::before { transform: translateX(16px); } }
      &:disabled { opacity: 0.5; cursor: not-allowed; }
    }
    .every { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; color: var(--text-2); }
    .every select, .row--sub select { min-height: 32px; }
    .row--sub { font-size: 13px; color: var(--text-2); }
    .next { display: flex; flex-wrap: wrap; align-items: center; gap: 4px; margin: 0; min-height: 20px; font-size: 13px; color: var(--text-2); }
    .next--error { color: var(--critical-text); }
    .retry { min-height: 0; padding: 0 2px; font-size: 13px; }
    .foot .btn[aria-disabled='true'] { opacity: 0.6; cursor: not-allowed; background: var(--surface); }
    .field__error { font-size: 13px; }
    @media (prefers-reduced-motion: reduce) { .sw input, .sw input::before { transition: none; } }
    @media (pointer: coarse) { .sw, .foot .btn { min-height: 44px; } .every select, .row--sub select { min-height: 44px; } }
  `,
})
export class SyncScheduleForm {
  private readonly sync = inject(SyncService);
  protected readonly schedule = httpResource<SyncSchedule>(() => '/api/sync/schedule');
  protected readonly hoursList = INTERVAL_HOURS;
  protected readonly lookbackList = LOOKBACK_DAYS;
  protected readonly label = lookbackLabel;

  private readonly saved = computed(() => (this.schedule.hasValue() ? this.schedule.value() : null));
  protected readonly ready = computed(() => this.saved() !== null);
  protected readonly enabled = linkedSignal(() => this.saved()?.enabled ?? false);
  protected readonly hours = linkedSignal(() => this.saved()?.intervalHours ?? DEFAULT_INTERVAL_HOURS);
  protected readonly lookback = linkedSignal<number | null>(() => this.saved()?.lookbackDays ?? null);
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly savedNote = signal(false);

  protected readonly dirty = computed(() => {
    const s = this.saved();
    return !!s && scheduleChanged({ enabled: this.enabled(), intervalHours: this.hours(), lookbackDays: this.lookback() }, s);
  });
  protected readonly next = computed(() => {
    const s = this.saved();
    // Lần tới tính theo lịch đã lưu; đang sửa dở thì nhắc phải bấm Lưu.
    return s ? (this.dirty() ? 'Chưa lưu thay đổi.' : nextRunText(s)) : '';
  });
  /** Lỗi tải lịch chỉ hiện khi không có số cũ để giữ. */
  protected readonly loadFailure = computed(() => {
    const err = this.schedule.error();
    if (!err || this.schedule.hasValue()) return null;
    const p = toProblem(err);
    if (p.status === 403) return { text: 'Không có quyền xem lịch tự động.', retry: false };
    return { text: 'Không tải được lịch tự động.', retry: true };
  });

  constructor() {
    // Bấm "Đồng bộ" xong thì `lastRunAt`, `nextRunAt` đổi: tải lại.
    const start = this.sync.changed();
    effect(() => {
      if (this.sync.changed() !== start) this.schedule.reload();
    });
  }

  protected setEnabled(v: boolean): void {
    this.enabled.set(v);
    this.touched();
  }

  protected setHours(v: number): void {
    this.hours.set(v);
    this.touched();
  }

  protected setLookback(v: string): void {
    this.lookback.set(v === '' ? null : +v);
    this.touched();
  }

  private touched(): void {
    this.saveError.set(null);
    this.savedNote.set(false);
  }

  protected async save(): Promise<void> {
    if (!this.dirty() || this.saving()) return;
    this.saving.set(true);
    this.touched();
    try {
      this.schedule.set(await this.sync.saveSchedule({ enabled: this.enabled(), intervalHours: this.hours(), lookbackDays: this.lookback() }));
      this.savedNote.set(true);
    } catch (err) {
      this.saveError.set(scheduleFailure(toProblem(err)));
    } finally {
      this.saving.set(false);
    }
  }
}
