import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DashboardState } from '../../core/dashboard-state';
import { vnDateTime } from '../../core/data-source';
import { DateInput } from '../../shared/date-input';
import { Icon } from '../../shared/icon';
import { vnDay } from '../admin/audit-time';
import { SyncService } from './sync-api';
import { SyncScheduleForm } from './sync-schedule-form';
import { SyncSchedule } from './sync-schedule-rules';
import { EARLIEST_SYNC_DAY, RangeErrors, SyncStatusDto, defaultSyncFrom, displayDay, runSummary, validateSyncRange } from './sync-rules';

/**
 * Nút "Đồng bộ dữ liệu" trên thanh trên cùng (chỉ hiện khi `me.canSyncData`, shell lo phần ẩn hiện).
 * Form khoảng ngày là popover kiểu disclosure, không phải modal: nhẹ, không che số liệu đang xem, không lồng modal.
 * Esc đóng và trả focus về nút; bấm ra ngoài thì đóng. Đang chạy thì nút đổi chữ, nút gửi bị khoá.
 */
@Component({
  selector: 'app-sync-button',
  imports: [Icon, RouterLink, DateInput, SyncScheduleForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(keydown.escape)': 'close(true)',
    '(focusout)': 'onFocusOut($event)',
    '(document:pointerdown)': 'onDocumentPointer($event)',
  },
  template: `
    <button #trigger type="button" class="btn trigger" [attr.aria-expanded]="open()" [attr.aria-controls]="open() ? 'sync-panel' : null"
      [attr.aria-busy]="sync.running()" (click)="toggle()">
      <app-icon name="refresh" [size]="16" [class.spin]="sync.running()" />
      <span class="trigger__label">{{ sync.running() ? 'Đang đồng bộ…' : 'Đồng bộ dữ liệu' }}</span>
      <span class="sr-only trigger__sr">{{ sync.running() ? 'Đang đồng bộ dữ liệu' : 'Đồng bộ dữ liệu' }}</span>
    </button>
    @if (open()) {
      <section class="panel" id="sync-panel" aria-labelledby="sync-title">
        <h2 id="sync-title">Đồng bộ số liệu từ TOS</h2>
        <p class="muted">{{ lastSuccess() }}</p>
        <app-sync-schedule-form />
        <h3 class="sub">Đồng bộ ngay</h3>

        <form class="form" novalidate (submit)="$event.preventDefault(); submit()">
          <div class="dates">
            <div class="field">
              <label for="sync-from">Từ ngày</label>
              <app-date-input inputId="sync-from" [value]="from()" [max]="to() || today" [min]="earliest" [clearable]="true"
                [disabled]="sync.running()" (valueChange)="setFrom($event)"
                [invalid]="!!errors().from" describedBy="sync-from-err sync-hint" />
              @if (errors().from; as e) { <p class="field__error" id="sync-from-err"><app-icon name="critical" [size]="14" />{{ e }}</p> }
            </div>
            <div class="field">
              <label for="sync-to">Đến ngày</label>
              <app-date-input inputId="sync-to" [value]="to()" [min]="from()" [max]="today" [clearable]="true"
                [disabled]="sync.running()" (valueChange)="setTo($event)"
                [invalid]="!!errors().to" describedBy="sync-to-err sync-hint" />
              @if (errors().to; as e) { <p class="field__error" id="sync-to-err"><app-icon name="critical" [size]="14" />{{ e }}</p> }
            </div>
          </div>
          <p class="hint" id="sync-hint">{{ hint() }}</p>

          <div class="status" aria-live="polite">
            @if (sync.running()) {
              <p class="note" role="status"><app-icon name="refresh" [size]="16" class="spin" />Đang đọc TOS và ghi số tổng hợp. Thường mất vài giây; có thể đóng khung này, việc vẫn chạy tiếp.</p>
            } @else if (sync.lastOutcome(); as o) {
              @if (o.ok) {
                <p class="note note--ok" role="status"><app-icon name="good" [size]="16" />Đã đồng bộ {{ summary(o.run) }} Số trên màn đã được tải lại.</p>
              } @else if (o.failure.title) {
                <div class="note note--error" role="alert">
                  <app-icon name="critical" [size]="16" />
                  <p>{{ o.failure.title }}@if (o.failure.hint) { {{ ' ' + o.failure.hint }} }</p>
                </div>
              }
            }
          </div>

          <div class="actions">
            <a class="btn btn--link" routerLink="/quan-tri/dong-bo" (click)="close()">Xem lịch sử đồng bộ</a>
            <button type="submit" class="btn btn--primary" [disabled]="sync.running()">
              {{ sync.running() ? 'Đang đồng bộ…' : 'Đồng bộ' }}
            </button>
          </div>
        </form>
      </section>
    }
  `,
  styles: `
    :host { position: relative; display: block; }
    .trigger { min-height: 36px; white-space: nowrap; }
    .trigger[aria-expanded='true'] { background: var(--surface-2); }
    .trigger__sr { display: none; }
    .spin { animation: spin 1s linear infinite; }
    @keyframes spin { to { transform: rotate(360deg); } }
    @media (prefers-reduced-motion: reduce) { .spin { animation: none; } }
    .panel {
      position: absolute; right: 0; top: calc(100% + 6px); z-index: 30; width: min(380px, calc(100vw - 24px));
      padding: 16px; border: 1px solid var(--border); border-radius: var(--radius); background: var(--surface);
      box-shadow: var(--shadow-hover);
    }
    h2 { margin: 0; font-size: 15px; font-weight: 650; }
    .muted { margin: 2px 0 8px; font-size: 13px; color: var(--text-2); }
    .sub { margin: 10px 0 6px; font-size: 14px; font-weight: 600; }
    .form { display: grid; gap: 10px; }
    .dates { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
    .field { display: grid; gap: 4px; margin: 0; min-width: 0; align-content: start; }
    .field label { font-size: 13px; font-weight: 600; }
    .field__error { font-size: 13px; }
    .input {
      width: 100%; min-height: 40px; padding: 0 10px; border: 1px solid var(--border-strong); border-radius: 8px;
      background-color: var(--surface); color: var(--text-1); font: inherit;
      &[aria-invalid='true'] { border-color: var(--critical-text); }
      &:disabled { background-color: var(--surface-2); color: var(--text-2); }
    }
    .hint { margin: 0; font-size: 13px; color: var(--text-3); }
    .status:empty { display: none; }
    .note { display: flex; gap: 8px; align-items: flex-start; margin: 0; padding: 8px 10px; border-radius: 8px; background: var(--surface-2); font-size: 13px; color: var(--text-1); }
    .note p { margin: 0; }
    .note .icon { flex: none; margin-top: 1px; }
    .note--ok { background: var(--good-soft); .icon { color: var(--good-text); } }
    .note--error { background: var(--critical-soft); .icon { color: var(--critical-text); } }
    .actions { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-top: 4px; }
    .actions .btn--link { min-height: 36px; font-size: 13px; }
    @media (max-width: 600px) {
      .trigger { padding: 0 10px; }
      .trigger__label { display: none; }
      .trigger__sr { display: inline; }
      .dates { grid-template-columns: 1fr; }
      /* Bảng neo theo thanh trên cùng (phần tử định vị gần nhất), không tràn ra mép trái màn hình. */
      :host { position: static; }
      .panel { left: var(--page-pad); right: var(--page-pad); width: auto; top: calc(100% + 4px); }
    }
    @media (pointer: coarse) { .trigger, .input, .actions .btn { min-height: 44px; } }
  `,
})
export class SyncButton {
  protected readonly sync = inject(SyncService);
  private readonly state = inject(DashboardState);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');

  protected readonly open = signal(false);
  protected readonly from = signal('');
  protected readonly to = signal('');
  protected readonly today = vnDay();
  protected readonly earliest = EARLIEST_SYNC_DAY;
  private readonly submitted = signal(false);
  /** Lỗi theo ô do server trả, giữ tới khi người dùng sửa ô đó. */
  private readonly serverErrors = signal<RangeErrors>({});

  /** Lịch sử chỉ tải khi mở form, để gợi ý ngày server sẽ tự chọn. */
  private readonly runs = httpResource<SyncStatusDto>(() => (this.open() ? { url: '/api/sync/runs', params: { page: 1, pageSize: 100 } } : undefined));
  /** v1.13: số ngày lấy lại của lịch quyết định "Từ ngày" mặc định. Lưu lịch xong thì đọc lại. */
  private readonly schedule = httpResource<SyncSchedule>(() => (this.open() ? '/api/sync/schedule' : undefined));

  constructor() {
    const start = this.sync.scheduleSaved();
    effect(() => {
      if (this.sync.scheduleSaved() !== start) this.schedule.reload();
    });
  }

  protected readonly errors = computed<RangeErrors>(() => {
    const local = validateSyncRange(this.from(), this.to(), this.today);
    // Ngày sau hôm nay hay khoảng sai báo ngay khi chọn; còn lại hiện sau khi bấm Đồng bộ.
    return { ...(this.submitted() || this.from() || this.to() ? local : {}), ...this.serverErrors() };
  });

  protected readonly lastSuccess = computed(() => {
    const at = this.state.meta.hasValue() ? this.state.meta.value().lastSyncAt : undefined;
    if (at === undefined) return 'Lần thành công gần nhất: đang tải…';
    return at ? `Lần thành công gần nhất: ${vnDateTime(at)}` : 'Chưa đồng bộ lần nào.';
  });

  protected readonly hint = computed(() => {
    const toText = this.to() ? displayDay(this.to()) : 'hôm nay';
    if (this.from()) return `Đồng bộ từ ${displayDay(this.from())} đến ${toText}. Số trong khoảng này được thay bằng số mới từ TOS.`;
    if (!this.runs.hasValue() || !this.schedule.hasValue()) return `Để trống "Từ ngày" thì máy chủ tự chọn (lần đầu: từ 01/12/2024). Đến ngày để trống là hôm nay.`;
    const from = defaultSyncFrom(this.runs.value().items, this.to() || this.today, this.schedule.value().lookbackDays, this.today);
    return `Để trống "Từ ngày" thì máy chủ tự chọn: từ ${displayDay(from)} đến ${toText}.`;
  });

  protected summary = runSummary;

  protected toggle(): void {
    if (this.open()) {
      this.close();
      return;
    }
    if (!this.sync.running()) this.sync.clearOutcome();
    this.open.set(true);
  }

  close(returnFocus = false): void {
    if (!this.open()) return;
    this.open.set(false);
    this.submitted.set(false);
    this.serverErrors.set({});
    if (returnFocus) this.trigger().nativeElement.focus();
  }

  protected onFocusOut(event: FocusEvent): void {
    const next = event.relatedTarget as Node | null;
    if (next && !this.host.nativeElement.contains(next)) this.close();
  }

  protected onDocumentPointer(event: PointerEvent): void {
    if (!this.host.nativeElement.contains(event.target as Node)) this.close();
  }

  protected setFrom(v: string): void {
    this.from.set(v);
    this.serverErrors.set({});
  }

  protected setTo(v: string): void {
    this.to.set(v);
    this.serverErrors.set({});
  }

  protected async submit(): Promise<void> {
    if (this.sync.running()) return;
    this.submitted.set(true);
    this.serverErrors.set({});
    const local = validateSyncRange(this.from(), this.to(), this.today);
    if (local.from || local.to) {
      this.focusField(local.from ? 'from' : 'to');
      return;
    }
    const outcome = await this.sync.run(this.from(), this.to());
    if (outcome.ok) {
      this.submitted.set(false);
      this.runs.reload();
      return;
    }
    const f = outcome.failure.fields;
    this.serverErrors.set(f);
    if (f.from || f.to) this.focusField(f.from ? 'from' : 'to');
    else this.runs.reload();
  }

  private focusField(which: 'from' | 'to'): void {
    // Panel có thể đã đóng trong lúc chờ; khi đó không có ô để focus.
    this.host.nativeElement.querySelector<HTMLInputElement>(`#sync-${which}`)?.focus();
  }
}
