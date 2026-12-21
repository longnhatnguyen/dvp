import { ChangeDetectionStrategy, Component, computed, inject, signal, WritableSignal } from '@angular/core';
import { Icon } from '../../shared/icon';
import { DateInput } from '../../shared/date-input';
import { Pager } from '../../shared/pager';
import { DEFAULT_PAGE_SIZE } from '../../shared/pager-rules';
import { loadError } from '../admin/admin-api';
import { addDays, displayDay, spanDays, vnDay } from '../admin/audit-time';
import { AuthService } from '../../core/auth';
import { hasPermission } from '../../core/auth-rules';
import { EXACT_ID_RE, GateApi, PassDto, PassQuery } from './gate-api';
import { GateEdit } from './gate-edit';
import { GateEdits } from './gate-edits';
import { formatAt } from './gate-scan';

const MAX_DAYS = 366;

/** Khối "Tra cứu" (`gate.gt_history.view`): lịch sử vào ra theo số giấy CCCD/CMND hoặc họ tên (để trống = mọi người) trong khoảng ngày. */
@Component({
  selector: 'app-gate-lookup',
  imports: [Icon, DateInput, Pager, GateEdit, GateEdits],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss', './gate.scss', './gate-lookup.scss'],
  template: `
    <section class="card" aria-labelledby="gl-title" [attr.aria-busy]="res.isLoading()">
      <h2 id="gl-title" class="card-title">Tra cứu lịch sử</h2>
      <form class="filters" role="search" aria-label="Tra cứu lịch sử vào ra" (submit)="$event.preventDefault(); apply(idBox.value)">
        <div class="field">
          <label for="gl-id">Số giấy hoặc họ tên</label>
          <input #idBox id="gl-id" class="input" maxlength="100" autocomplete="off" placeholder="Để trống: mọi người"
            [attr.aria-invalid]="!!idError()" aria-describedby="gl-id-err" />
        </div>
        <div class="field">
          <label for="gl-from">Từ ngày</label>
          <app-date-input inputId="gl-from" [value]="from()" [max]="to()" (valueChange)="from.set($event); page.set(1)" [invalid]="!!rangeError()" />
        </div>
        <div class="field">
          <label for="gl-to">Đến ngày</label>
          <app-date-input inputId="gl-to" [value]="to()" [min]="from()" (valueChange)="to.set($event); page.set(1)" [invalid]="!!rangeError()" />
        </div>
        <fieldset class="field checks">
          <legend class="field__label">Giới tính</legend>
          <div class="checks__row">
            @for (g of ['Nam', 'Nữ']; track g) {
              <label class="check" [class.check--a]="g === 'Nam'" [class.check--b]="g === 'Nữ'"><input type="checkbox" [checked]="genders().includes(g)" (change)="toggle(genders, g)" />{{ g }}</label>
            }
          </div>
        </fieldset>
        <fieldset class="field checks">
          <legend class="field__label">Vào/Ra</legend>
          <div class="checks__row">
            @for (d of dirs; track d.v) {
              <label class="check" [class.check--a]="d.v === 'in'" [class.check--b]="d.v === 'out'"><input type="checkbox" [checked]="directions().includes(d.v)" (change)="toggle(directions, d.v)" />{{ d.t }}</label>
            }
          </div>
        </fieldset>
        <button type="submit" class="btn btn--primary"><app-icon name="adminSearch" [size]="16" />Tra cứu</button>
        @if (idError() || rangeError(); as e) { <p class="field__error filters__err" id="gl-id-err" role="alert">{{ e }}</p> }
      </form>

      @if (!query()) {
      } @else if (!result() && failure(); as f) {
        <div class="alert" role="alert"><app-icon [name]="f.forbidden ? 'lock' : 'critical'" [size]="18" />
          <p>{{ f.message }}</p>
          @if (f.retry) { <button type="button" class="btn" (click)="res.reload()">Thử lại</button> }
        </div>
      } @else if (!result()) {
        <div aria-label="Đang tải lịch sử">@for (i of [1, 2, 3, 4, 5]; track i) { <div class="skel skel-block"></div> }</div>
      } @else if (result()!.total === 0) {
        <p class="empty">Không có lượt vào ra nào {{ who() }} từ {{ displayDay(query()!.from) }} đến {{ displayDay(query()!.to) }}.</p>
      } @else {
        @if (res.error()) { <p class="alert" role="alert"><app-icon name="critical" [size]="16" />Không tải được trang này. Đang hiện kết quả trước đó.</p> }
        <div class="table-wrap">
          <table class="data-table history">
            <thead><tr><th scope="col">Giờ</th><th scope="col">Hướng</th><th scope="col">Họ tên</th><th scope="col">Số giấy</th><th scope="col">Ngày sinh</th><th scope="col">Giới tính</th><th scope="col">Ghi chú</th><th scope="col">Lý do sửa</th><th scope="col">Người ghi</th>@if (canEdit()) { <th scope="col"><span class="sr-only">Sửa</span></th> }</tr></thead>
            <tbody>
              @for (r of result()!.items; track r.id) {
                <tr>
                  <td class="nowrap" data-label="Giờ">{{ formatAt(r.at) }}</td>
                  <td data-label="Hướng"><span class="dir" [class.dir--out]="r.direction === 'out'">{{ r.direction === 'in' ? 'Vào' : 'Ra' }}</span></td>
                  <td class="name" data-label="Họ tên">{{ r.fullName }}</td>
                  <td class="nowrap" data-label="Số giấy"><span class="mono">{{ r.idNumber }}</span> <small class="doc">{{ r.docType || 'CCCD' }}</small></td>
                  <td class="nowrap" data-label="Ngày sinh">{{ r.dateOfBirth ? displayDay(r.dateOfBirth) : '—' }}</td>
                  <td data-label="Giới tính">@if (r.gender) { <span class="dir" [class.dir--out]="r.gender === 'Nữ'">{{ r.gender }}</span> } @else { — }</td>
                  <td class="note" data-label="Ghi chú">{{ r.note || '—' }}</td>
                  <td class="note" data-label="Lý do sửa">@if (r.editReason) { <button type="button" class="link-btn" (click)="history.set(r)" title="Xem các lần sửa">{{ r.editReason }}</button><small class="edited">{{ r.editedBy }} · {{ r.editedAt ? formatAt(r.editedAt) : '' }}</small> } @else { — }</td>
                  <td translate="no" data-label="Người ghi">{{ r.recordedBy }}</td>
                  @if (canEdit()) { <td class="act"><button type="button" class="icon-btn" (click)="editing.set(r)" [attr.aria-label]="'Sửa lượt của ' + r.fullName"><app-icon name="adminPencil" [size]="16" /></button></td> }
                </tr>
              }
            </tbody>
          </table>
        </div>
        <app-pager label="Phân trang lịch sử vào ra" [total]="result()!.total" [page]="page()" [pageSize]="pageSize()"
          (pageChange)="page.set($event)" (pageSizeChange)="pageSize.set($event); page.set(1)" />
      }
    </section>
    @if (history(); as p) { <app-gate-edits [pass]="p" (closed)="history.set(null)" /> }
    @if (editing(); as p) { <app-gate-edit [pass]="p" (closed)="editing.set(null)" /> }
  `,
})
export class GateLookup {
  private readonly api = inject(GateApi);
  private readonly me = inject(AuthService).me;
  /** Sửa lượt cần cả quyền ghi lượt và quyền xem lịch sử (contract v1.24). */
  protected readonly canEdit = computed(() => hasPermission(this.me(), 'gate.scan') && hasPermission(this.me(), 'gate.gt_history.view'));
  protected readonly editing = signal<PassDto | null>(null);
  protected readonly history = signal<PassDto | null>(null);
  protected readonly displayDay = displayDay;
  protected readonly formatAt = formatAt;

  private readonly today = vnDay();
  protected readonly from = signal(addDays(this.today, -6));
  protected readonly to = signal(this.today);
  protected readonly idNumber = signal('');
  // Chọn nhiều: tích cả hai hoặc không tích = tất cả; chỉ gửi lọc khi tích đúng một.
  protected readonly genders = signal<string[]>([]);
  protected readonly directions = signal<string[]>([]);
  protected readonly dirs = [{ v: 'in', t: 'Vào' }, { v: 'out', t: 'Ra' }];
  protected toggle(list: WritableSignal<string[]>, v: string): void {
    list.update(a => (a.includes(v) ? a.filter(x => x !== v) : [...a, v]));
    this.page.set(1);
  }
  protected readonly idError = signal<string | null>(null);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(DEFAULT_PAGE_SIZE);

  protected readonly rangeError = computed(() => {
    if (!this.from() || !this.to()) return 'Chọn đủ hai ngày.';
    if (this.from() > this.to()) return 'Ngày bắt đầu phải trước hoặc trùng ngày kết thúc.';
    if (spanDays(this.from(), this.to()) > MAX_DAYS) return `Khoảng ngày tối đa ${MAX_DAYS} ngày.`;
    return null;
  });

  protected readonly query = computed<PassQuery | undefined>(() =>
    this.rangeError() ? undefined : { idNumber: this.idNumber(), gender: this.genders().length === 1 ? this.genders()[0] : '', direction: this.directions().length === 1 ? this.directions()[0] : '', from: this.from(), to: this.to(), page: this.page(), pageSize: this.pageSize() });
  protected readonly res = this.api.passesResource(() => this.query());
  protected readonly result = computed(() => (this.res.hasValue() ? this.res.value() : null));
  protected readonly failure = computed(() => (this.res.error() ? loadError(this.res.error()) : null));
  protected readonly who = computed(() => (this.idNumber() ? (EXACT_ID_RE.test(this.idNumber()) ? `của số giấy ${this.idNumber()}` : `khớp "${this.idNumber()}"`) : ''));

  protected apply(raw: string): void {
    const v = raw.trim().replace(/\s+/g, ' ');
    this.idError.set(null);
    this.idNumber.set(v);
    this.page.set(1);
  }
}
