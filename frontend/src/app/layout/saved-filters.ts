import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { toProblem } from '../core/auth-rules';
import { DashboardState } from '../core/dashboard-state';
import { CompareMode } from '../core/models';
import { PersonalData } from '../core/personal';
import {
  FILTER_LIMIT, FILTER_NAME_MAX, SavedFilter, canLatest, filterNameError, filterProblem, filterQuery, filterRequest, filterSummary,
} from '../core/personal-rules';
import { PERIOD_LABEL, PeriodSel, selectionLabel } from '../core/period-rules';
import { Icon } from '../shared/icon';

let nextId = 0;

type Mode = { kind: 'list' } | { kind: 'save' } | { kind: 'rename'; id: number } | { kind: 'delete'; id: number };

/**
 * Nội dung "Bộ lọc đã lưu" (contract v1.15 mục 17.1): danh sách để áp, "Lưu bộ lọc hiện tại…", đổi tên, xoá.
 * Mọi thao tác làm ngay trong khung (không mở hộp thoại lồng), để dùng chung cho ô bật lên trên thanh lọc và cho bảng
 * chọn kỳ trên điện thoại. Áp chỉ đổi query của URL, giữ màn đang xem.
 */
@Component({
  selector: 'app-saved-filters',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (mode().kind) {
      @case ('save') {
        <form class="form" (submit)="$event.preventDefault(); save()" novalidate>
          <p class="form__what">Lưu: <b>{{ currentText() }}</b></p>
          <label class="lbl" [for]="uid + '-name'">Tên bộ lọc</label>
          <input #nameEl class="input" [id]="uid + '-name'" [attr.maxlength]="nameMax" autocomplete="off" [value]="name()" (input)="setName($any($event.target).value)"
            [attr.aria-invalid]="!!nameError()" [attr.aria-describedby]="nameError() ? uid + '-err' : null" />
          @if (latestAllowed()) {
            <label class="check">
              <input type="checkbox" [checked]="latest()" (change)="latest.set($any($event.target).checked)" />
              <span>Luôn lấy kỳ mới nhất<span class="check__hint">{{ latest() ? 'Mỗi lần áp lấy ' + latestText() : 'Giữ cố định ' + currentPeriod() }}</span></span>
            </label>
          }
          <ng-container *ngTemplateOutlet="errorTpl" />
          <div class="form__actions">
            <button type="button" class="btn" (click)="back()" [disabled]="busy()">Huỷ</button>
            <button type="submit" class="btn btn--primary" [disabled]="busy()">{{ busy() ? 'Đang lưu…' : 'Lưu' }}</button>
          </div>
        </form>
      }
      @default {
        @if (personal.filters.error() && !personal.filters.hasValue()) {
          <div class="state" role="alert">
            <p>Không tải được bộ lọc đã lưu.</p>
            <button type="button" class="btn" (click)="personal.loadFilters()"><app-icon name="refresh" [size]="16" />Thử lại</button>
          </div>
        } @else if (!personal.filters.hasValue()) {
          <div class="state" aria-busy="true"><span class="skel-line"></span><span class="skel-line skel-line--short"></span><span class="sr-only">Đang tải bộ lọc đã lưu</span></div>
        } @else if (!list().length) {
          <p class="state state--empty">Chưa có bộ lọc nào. Lưu kỳ và kiểu so sánh đang chọn để mở lại nhanh.</p>
        } @else {
          <ul class="list" [attr.aria-label]="'Bộ lọc đã lưu, ' + list().length + ' mục'">
            @for (f of list(); track f.id) {
              <li class="row">
                @switch (rowMode(f.id)) {
                  @case ('rename') {
                    <form class="inline" (submit)="$event.preventDefault(); rename(f)" novalidate>
                      <label class="sr-only" [for]="uid + '-rn'">Tên mới cho {{ f.name }}</label>
                      <input #nameEl class="input" [id]="uid + '-rn'" [attr.maxlength]="nameMax" autocomplete="off" [value]="name()" (input)="setName($any($event.target).value)"
                        [attr.aria-invalid]="!!nameError()" [attr.aria-describedby]="nameError() ? uid + '-err' : null" />
                      <ng-container *ngTemplateOutlet="errorTpl" />
                      <div class="form__actions">
                        <button type="button" class="btn" (click)="back()" [disabled]="busy()">Huỷ</button>
                        <button type="submit" class="btn btn--primary" [disabled]="busy()">{{ busy() ? 'Đang lưu…' : 'Đổi tên' }}</button>
                      </div>
                    </form>
                  }
                  @case ('delete') {
                    <div class="inline">
                      <p class="confirm">Xoá bộ lọc <b>{{ f.name }}</b>?</p>
                      <ng-container *ngTemplateOutlet="errorTpl" />
                      <div class="form__actions">
                        <button #cancelEl type="button" class="btn" (click)="back()" [disabled]="busy()">Huỷ</button>
                        <button type="button" class="btn btn--danger" (click)="remove(f)" [disabled]="busy()">{{ busy() ? 'Đang xoá…' : 'Xoá' }}</button>
                      </div>
                    </div>
                  }
                  @default {
                    <button type="button" class="apply" (click)="apply(f)">
                      <span class="apply__name">{{ f.name }}</span>
                      <span class="apply__sub">{{ summary(f) }}</span>
                    </button>
                    <button type="button" class="icon-btn" [attr.aria-label]="'Đổi tên ' + f.name" title="Đổi tên" (click)="startRename(f)"><app-icon name="adminPencil" [size]="16" /></button>
                    <button type="button" class="icon-btn" [attr.aria-label]="'Xoá ' + f.name" title="Xoá" (click)="startDelete(f)"><app-icon name="adminTrash" [size]="16" /></button>
                  }
                }
              </li>
            }
          </ul>
        }
        @if (mode().kind === 'list' && error(); as e) { <p class="err" role="alert">{{ e.text }}</p> }
        @if (personal.filters.hasValue()) {
          @if (list().length >= limit) {
            <p class="note">Đã có {{ limit }} bộ lọc, mức tối đa. Xoá bớt để lưu thêm.</p>
          } @else {
            <button type="button" class="btn btn--block add" [disabled]="!selection()" (click)="startSave()">
              <app-icon name="adminPlus" [size]="16" />Lưu bộ lọc hiện tại…
            </button>
          }
        }
      }
    }

    <ng-template #errorTpl>
      @if (error(); as e) { <p class="err" [id]="uid + '-err'" role="alert">{{ e.text }}</p> }
    </ng-template>
  `,
  styles: `
    :host { display: grid; gap: 10px; }
    .list { list-style: none; margin: 0; padding: 0; display: grid; gap: 2px; }
    .row { display: flex; align-items: center; gap: 2px; min-width: 0; }
    .apply {
      flex: 1; min-width: 0; display: grid; gap: 1px; min-height: 44px; padding: 6px 10px; border: 0; border-radius: 8px;
      background: none; color: var(--text-1); font: inherit; text-align: left; cursor: pointer;
      &:hover { background: var(--surface-2); }
    }
    .apply__name, .apply__sub { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .apply__name { font-size: 14px; font-weight: 600; }
    .apply__sub { font-size: 12px; color: var(--text-2); font-variant-numeric: tabular-nums; }
    .row .icon-btn { width: 36px; height: 36px; }
    .inline, .form { display: grid; gap: 8px; flex: 1; min-width: 0; padding: 4px 0; }
    .form__what, .confirm { margin: 0; font-size: 14px; color: var(--text-2); b { color: var(--text-1); } }
    .lbl { font-size: 13px; font-weight: 600; color: var(--text-1); }
    .check { display: flex; align-items: flex-start; gap: 8px; font-size: 14px; cursor: pointer; input { margin-top: 3px; accent-color: var(--check); width: 16px; height: 16px; } }
    .check__hint { display: block; font-size: 12px; color: var(--text-2); }
    .form__actions { display: flex; justify-content: flex-end; gap: 8px; }
    .btn--danger { border-color: var(--critical-text); background: var(--critical-text); color: #fff; font-weight: 600; &:hover:not(:disabled) { background: var(--critical-text); opacity: 0.9; } }
    .err { margin: 0; font-size: 13px; font-weight: 500; color: var(--critical-text); }
    .note, .state--empty { margin: 0; font-size: 13px; color: var(--text-2); }
    .state { display: grid; gap: 8px; justify-items: start; p { margin: 0; font-size: 13px; color: var(--text-2); } }
    .add { justify-content: center; }
    @media (pointer: coarse) { .row .icon-btn { width: 44px; height: 44px; } .form__actions .btn { min-height: 44px; } }
  `,
})
export class SavedFilters {
  /** Kỳ và kiểu so sánh sẽ lưu: thanh lọc truyền kỳ đang áp, bảng chọn kỳ truyền bản nháp. */
  readonly selection = input<PeriodSel | null>(null);
  readonly compare = input<CompareMode>('yoy');
  /** Đã áp một bộ lọc: khung chứa tự đóng. */
  readonly applied = output<void>();

  protected readonly personal = inject(PersonalData);
  private readonly state = inject(DashboardState);
  private readonly injector = inject(Injector);
  protected readonly uid = `sf-${++nextId}`;
  protected readonly limit = FILTER_LIMIT;
  protected readonly nameMax = FILTER_NAME_MAX;
  protected readonly summary = filterSummary;

  protected readonly list = this.personal.filterList;
  protected readonly mode = signal<Mode>({ kind: 'list' });
  protected readonly name = signal('');
  protected readonly latest = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal<{ field: 'name' | null; text: string } | null>(null);
  protected readonly nameError = computed(() => (this.error()?.field === 'name' ? this.error()!.text : null));

  protected readonly latestAllowed = computed(() => !!this.selection() && canLatest(this.selection()!.type));
  protected readonly currentPeriod = computed(() => {
    const s = this.selection();
    return s ? selectionLabel(s) : '';
  });
  protected readonly latestText = computed(() => {
    const s = this.selection();
    return s ? `${PERIOD_LABEL[s.type].toLowerCase()} mới nhất` : '';
  });
  protected readonly currentText = computed(() => {
    const s = this.selection();
    if (!s) return '';
    const p = this.currentPeriod();
    return `${p.charAt(0).toUpperCase()}${p.slice(1)} · so ${this.compare() === 'prev' && s.type !== 'ytd' ? 'kỳ trước' : 'cùng kỳ'}`;
  });

  private readonly nameEl = viewChild<ElementRef<HTMLInputElement>>('nameEl');
  private readonly cancelEl = viewChild<ElementRef<HTMLButtonElement>>('cancelEl');

  constructor() {
    this.personal.loadFilters();
  }

  protected rowMode(id: number): 'rename' | 'delete' | 'view' {
    const m = this.mode();
    return (m.kind === 'rename' || m.kind === 'delete') && m.id === id ? m.kind : 'view';
  }

  protected setName(v: string): void {
    this.name.set(v);
    if (this.error()?.field === 'name') this.error.set(null);
  }

  protected apply(f: SavedFilter): void {
    this.state.applyQuery(filterQuery(f));
    this.applied.emit();
  }

  protected startSave(): void {
    this.enter({ kind: 'save' }, '');
    this.latest.set(true);
  }

  protected startRename(f: SavedFilter): void {
    this.enter({ kind: 'rename', id: f.id }, f.name);
  }

  protected startDelete(f: SavedFilter): void {
    this.enter({ kind: 'delete', id: f.id }, '');
  }

  protected back(): void {
    this.mode.set({ kind: 'list' });
    this.error.set(null);
  }

  protected async save(): Promise<void> {
    const sel = this.selection();
    if (!sel || this.busy()) return;
    if (this.checkName()) return;
    await this.send(() => this.personal.createFilter(filterRequest(this.name(), sel, this.compare(), this.latest())));
  }

  protected async rename(f: SavedFilter): Promise<void> {
    if (this.busy() || this.checkName(f.id)) return;
    if (this.name().trim() === f.name) return this.back();
    await this.send(() => this.personal.updateFilter(f.id, { ...f, name: this.name().trim() }));
  }

  protected async remove(f: SavedFilter): Promise<void> {
    if (this.busy()) return;
    await this.send(() => this.personal.deleteFilter(f.id));
  }

  private checkName(exceptId?: number): boolean {
    const err = filterNameError(this.name(), this.list(), exceptId);
    if (err) {
      this.error.set({ field: 'name', text: err });
      this.nameEl()?.nativeElement.focus();
    }
    return !!err;
  }

  private async send(call: () => Promise<unknown>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await call();
      this.mode.set({ kind: 'list' });
    } catch (err) {
      const p = filterProblem(toProblem(err));
      this.error.set(p);
      // Bộ lọc đã bị xoá ở nơi khác: tải lại danh sách và quay về danh sách.
      if (toProblem(err).status === 404) {
        this.mode.set({ kind: 'list' });
        this.personal.filters.reload();
      }
      if (p.field === 'name') this.nameEl()?.nativeElement.focus();
    } finally {
      this.busy.set(false);
    }
  }

  private enter(mode: Mode, name: string): void {
    this.mode.set(mode);
    this.name.set(name);
    this.error.set(null);
    afterNextRender(() => (this.nameEl()?.nativeElement ?? this.cancelEl()?.nativeElement)?.focus(), { injector: this.injector });
  }
}
