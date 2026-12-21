import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { Icon } from '../../shared/icon';
import { DateInput } from '../../shared/date-input';
import { problemMessage, toProblem } from '../admin/admin-api';
import { AdminDialog } from '../admin/admin-dialog';
import { GateApi, PassDto } from './gate-api';
import { Direction, DocType, Gender, validatePass } from './gate-rules';
import { DOC_TYPES, formatAt } from './gate-scan';

type Field = 'docType' | 'idNumber' | 'fullName' | 'dateOfBirth' | 'gender' | 'direction' | 'note' | 'editReason';
const FIELDS: Field[] = ['docType', 'idNumber', 'fullName', 'dateOfBirth', 'gender', 'direction', 'note', 'editReason'];

/** Sửa một lượt đã ghi (contract v1.24): bắt buộc lý do sửa; giờ ghi gốc không đổi. */
@Component({
  selector: 'app-gate-edit',
  imports: [AdminDialog, Icon, DateInput],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss', './gate.scss', './gate-doc-type.scss'],
  template: `
    <app-admin-dialog #dlg heading="Sửa lượt vào ra" [busy]="busy()" (closed)="closed.emit()">
      <form id="ge-form" class="form-grid" novalidate (submit)="$event.preventDefault(); save()">
        <div class="field field--wide">
          <span class="field__label">Giờ ghi (không đổi)</span>
          <p class="mono">{{ formatAt(pass().at) }} · {{ pass().recordedBy }}</p>
        </div>
        <div class="field">
          <span class="field__label" id="ge-doc">Loại giấy</span>
          <div class="seg seg--plain" role="group" aria-labelledby="ge-doc">
            @for (t of docTypes; track t) {
              <button type="button" [class.active]="docType() === t" [attr.aria-pressed]="docType() === t" (click)="docType.set(t); clear('docType'); clear('idNumber')">{{ t }}</button>
            }
          </div>
          @if (err().docType; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field">
          <label for="ge-id">Số {{ docType() }}</label>
          <input id="ge-id" class="input mono" inputmode="numeric" autocomplete="off" maxlength="12" [value]="idNumber()"
            (input)="idNumber.set($any($event.target).value.replace(/\\D/g, '')); clear('idNumber')" [attr.aria-invalid]="!!err().idNumber" aria-describedby="ge-id-err" />
          @if (err().idNumber; as e) { <p class="field__error" id="ge-id-err">{{ e }}</p> }
        </div>
        <div class="field">
          <label for="ge-name">Họ tên</label>
          <input id="ge-name" class="input" autocomplete="off" maxlength="100" [value]="fullName()" (input)="fullName.set($any($event.target).value); clear('fullName')"
            [attr.aria-invalid]="!!err().fullName" aria-describedby="ge-name-err" />
          @if (err().fullName; as e) { <p class="field__error" id="ge-name-err">{{ e }}</p> }
        </div>
        <div class="field">
          <label for="ge-dob">Ngày sinh</label>
          <app-date-input inputId="ge-dob" [value]="dateOfBirth()" (valueChange)="dateOfBirth.set($event); clear('dateOfBirth')" [invalid]="!!err().dateOfBirth" />
          @if (err().dateOfBirth; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field">
          <span class="field__label" id="ge-gender">Giới tính</span>
          <div class="seg" role="group" aria-labelledby="ge-gender">
            @for (g of genders; track g) {
              <button type="button" [class.active]="gender() === g" [attr.aria-pressed]="gender() === g" (click)="gender.set(gender() === g ? '' : g); clear('gender')">{{ g }}</button>
            }
          </div>
          @if (err().gender; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field">
          <span class="field__label" id="ge-dir">Hướng</span>
          <div class="seg seg--dir" role="group" aria-labelledby="ge-dir">
            <button type="button" [class.active]="direction() === 'in'" [attr.aria-pressed]="direction() === 'in'" (click)="direction.set('in')">Vào</button>
            <button type="button" [class.active]="direction() === 'out'" [attr.aria-pressed]="direction() === 'out'" (click)="direction.set('out')">Ra</button>
          </div>
          @if (err().direction; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field field--wide">
          <label for="ge-note">Ghi chú</label>
          <input id="ge-note" class="input" autocomplete="off" maxlength="500" [value]="note()" (input)="note.set($any($event.target).value); clear('note')" [attr.aria-invalid]="!!err().note" />
          @if (err().note; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field field--wide">
          <label for="ge-reason">Lý do sửa (bắt buộc)</label>
          <input id="ge-reason" class="input" autocomplete="off" maxlength="500" autofocus [value]="editReason()"
            (input)="editReason.set($any($event.target).value); clear('editReason')" [attr.aria-invalid]="!!err().editReason" aria-describedby="ge-reason-err" />
          @if (err().editReason; as e) { <p class="field__error" id="ge-reason-err">{{ e }}</p> }
        </div>
        @if (formError(); as e) { <p class="alert field--wide" role="alert"><app-icon name="critical" [size]="16" />{{ e }}</p> }
      </form>
      <div actions>
        @if (!changed()) { <span class="muted">Chưa có thay đổi</span> }
        <button type="button" class="btn" (click)="dlg.close()" [disabled]="busy()">Huỷ</button>
        <button type="submit" form="ge-form" class="btn btn--primary" [disabled]="busy() || !changed()" [title]="changed() ? '' : 'Chưa có thay đổi nào'">{{ busy() ? 'Đang lưu…' : 'Lưu thay đổi' }}</button>
      </div>
    </app-admin-dialog>
  `,
})
export class GateEdit implements OnInit {
  private readonly api = inject(GateApi);
  readonly pass = input.required<PassDto>();
  readonly closed = output<void>();
  protected readonly formatAt = formatAt;
  protected readonly genders: Gender[] = ['Nam', 'Nữ'];
  protected readonly docTypes = DOC_TYPES;

  protected readonly docType = signal<DocType>('CCCD');
  protected readonly idNumber = signal('');
  protected readonly fullName = signal('');
  protected readonly dateOfBirth = signal('');
  protected readonly gender = signal<Gender | ''>('');
  protected readonly direction = signal<Direction>('in');
  protected readonly note = signal('');
  protected readonly editReason = signal('');
  protected readonly err = signal<Partial<Record<Field, string>>>({});
  protected readonly formError = signal<string | null>(null);
  protected readonly busy = signal(false);
  /** Chỉ cho lưu khi ít nhất một ô khác bản gốc (lý do sửa không tính). */
  protected readonly changed = computed(() => {
    const p = this.pass();
    return this.docType() !== (p.docType ?? 'CCCD')
      || this.idNumber() !== p.idNumber
      || this.fullName().trim() !== p.fullName
      || this.dateOfBirth() !== (p.dateOfBirth ?? '')
      || this.gender() !== (p.gender ?? '')
      || this.direction() !== p.direction
      || this.note().trim() !== (p.note ?? '');
  });

  ngOnInit(): void {
    const p = this.pass();
    this.docType.set(p.docType ?? 'CCCD');
    this.idNumber.set(p.idNumber);
    this.fullName.set(p.fullName);
    this.dateOfBirth.set(p.dateOfBirth ?? '');
    this.gender.set(p.gender ?? '');
    this.direction.set(p.direction);
    this.note.set(p.note ?? '');
  }

  protected clear(f: Field): void {
    if (this.err()[f]) this.err.update(e => ({ ...e, [f]: undefined }));
    this.formError.set(null);
  }

  protected async save(): Promise<void> {
    if (this.busy() || !this.changed()) return;
    this.formError.set(null);
    const local: Partial<Record<Field, string>> = validatePass({ idNumber: this.idNumber(), fullName: this.fullName(), docType: this.docType() });
    if (!this.editReason().trim()) local.editReason = 'Nhập lý do sửa.';
    this.err.set(local);
    if (Object.keys(local).length) return;
    this.busy.set(true);
    try {
      await this.api.updatePass(this.pass().id, {
        idNumber: this.idNumber(),
        docType: this.docType(),
        fullName: this.fullName().trim(),
        ...(this.dateOfBirth() ? { dateOfBirth: this.dateOfBirth() } : {}),
        ...(this.gender() ? { gender: this.gender() as Gender } : {}),
        direction: this.direction(),
        ...(this.note().trim() ? { note: this.note().trim() } : {}),
        editReason: this.editReason().trim(),
      });
      // busy của hộp thoại chưa kịp cập nhật nên dlg.close() sẽ bị chặn; báo cha gỡ hộp thoại luôn.
      this.closed.emit();
    } catch (e) {
      const p = toProblem(e);
      const fe: Partial<Record<Field, string>> = {};
      for (const f of FIELDS) if (p.errors[f]?.length) fe[f] = p.errors[f].join(' ');
      this.err.set(fe);
      if (p.status !== 400 || !Object.keys(fe).length) this.formError.set(problemMessage(p));
    } finally {
      this.busy.set(false);
    }
  }
}
