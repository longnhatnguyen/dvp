import { ChangeDetectionStrategy, Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import { DateInput } from '../../shared/date-input';
import { problemMessage, toProblem } from '../admin/admin-api';
import { GateApi } from './gate-api';
import { CardFields, Direction, DocType, Gender, isIdNumber, mergeOcr, parseCccdOcrAll, parseCccdQr, suggestDirection, validatePass } from './gate-rules';
import { ocrCardText, readQrFromFile } from './qr-image';

type Field = 'docType' | 'idNumber' | 'fullName' | 'dateOfBirth' | 'gender' | 'direction' | 'note';
const FIELDS: Field[] = ['docType', 'idNumber', 'fullName', 'dateOfBirth', 'gender', 'direction', 'note'];
export const DOC_TYPES: DocType[] = ['CCCD', 'CMND'];
const READ_FAIL = 'Không đọc được mã QR lẫn chữ trên thẻ. Hãy chụp gần, rõ, đủ sáng mặt trước, hoặc nhập tay.';

/** Khối "Ghi lượt" cho bảo vệ (`gate.scan`): tải ảnh CCCD/CMND để tự điền (QR, hoặc chữ trên thẻ), hoặc nhập tay. */
@Component({
  selector: 'app-gate-scan',
  imports: [Icon, DateInput],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss', './gate.scss', './gate-doc-type.scss'],
  host: { '(paste)': 'onPaste($event)' },
  template: `
    <section class="card scan" aria-labelledby="gs-title">
      <h2 id="gs-title" class="card-title">Ghi lượt vào ra</h2>
      <div class="drop" [class.drop--over]="dragOver()" (dragover)="$event.preventDefault(); dragOver.set(true)"
        (dragleave)="dragOver.set(false)" (drop)="onDrop($event)">
        <label class="btn" for="gs-file"><app-icon name="download" [size]="16" />Tải ảnh CCCD, CMND</label>
        <input #file id="gs-file" class="sr-only" type="file" accept="image/*" (change)="onFile($event)" [disabled]="!!reading()" />
        <span class="drop__hint">hoặc kéo thả ảnh vào đây, hoặc dán (Ctrl+V). Ảnh chỉ đọc trên máy này, không gửi đi, không lưu.</span>
        @if (reading()) { <span class="page-head__busy" role="status"><span class="spinner" aria-hidden="true"></span>{{ reading() === 'ocr' ? 'Đang đọc chữ trên thẻ… (có thể mất vài chục giây)' : 'Đang đọc mã QR…' }}</span> }
      </div>
      @if (qrMsg(); as m) {
        <p class="alert" [class.alert--ok]="m.kind === 'ok'" [class.alert--warning]="m.kind === 'warn'" role="status"><app-icon [name]="m.kind === 'ok' ? 'check' : 'warning'" [size]="16" />{{ m.text }}</p>
      }

      <form class="form-grid" (submit)="$event.preventDefault(); save()" novalidate>
        <div class="field">
          <span class="field__label" id="gs-doc">Loại giấy</span>
          <div class="seg seg--plain" role="group" aria-labelledby="gs-doc">
            @for (t of docTypes; track t) {
              <button type="button" [class.active]="docType() === t" [attr.aria-pressed]="docType() === t" [disabled]="!!reading()" (click)="setDocType(t)">{{ t }}</button>
            }
          </div>
          @if (err().docType; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field">
          <label for="gs-id">Số {{ docType() }}</label>
          <input #idInput id="gs-id" class="input mono" [disabled]="!!reading()" inputmode="numeric" autocomplete="off" maxlength="12" [value]="idNumber()"
            (input)="setId($any($event.target).value)" [attr.aria-invalid]="!!err().idNumber" aria-describedby="gs-id-err" />
          @if (err().idNumber; as e) { <p class="field__error" id="gs-id-err">{{ e }}</p> }
        </div>
        <div class="field">
          <label for="gs-name">Họ tên</label>
          <input id="gs-name" class="input" [disabled]="!!reading()" autocomplete="off" [value]="fullName()" (input)="fullName.set($any($event.target).value); clear('fullName')"
            [attr.aria-invalid]="!!err().fullName" aria-describedby="gs-name-err" />
          @if (err().fullName; as e) { <p class="field__error" id="gs-name-err">{{ e }}</p> }
        </div>
        <div class="field">
          <label for="gs-dob">Ngày sinh</label>
          <app-date-input inputId="gs-dob" [value]="dateOfBirth()" (valueChange)="dateOfBirth.set($event); clear('dateOfBirth')" [invalid]="!!err().dateOfBirth" [disabled]="!!reading()" />
          @if (err().dateOfBirth; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        <div class="field">
          <span class="field__label" id="gs-gender">Giới tính</span>
          <div class="seg" role="group" aria-labelledby="gs-gender">
            @for (g of genders; track g) {
              <button type="button" [class.active]="gender() === g" [attr.aria-pressed]="gender() === g" [disabled]="!!reading()" (click)="gender.set(gender() === g ? '' : g)">{{ g }}</button>
            }
          </div>
        </div>
        <div class="field">
          <span class="field__label" id="gs-dir">Hướng</span>
          <div class="seg seg--dir" role="group" aria-labelledby="gs-dir">
            <button type="button" [class.active]="direction() === 'in'" [attr.aria-pressed]="direction() === 'in'" (click)="direction.set('in')">Vào</button>
            <button type="button" [class.active]="direction() === 'out'" [attr.aria-pressed]="direction() === 'out'" (click)="direction.set('out')">Ra</button>
          </div>
        </div>
        <div class="field field--wide">
          <label for="gs-note">Ghi chú (lý do vào, ra)</label>
          <input id="gs-note" class="input" autocomplete="off" maxlength="500" [value]="note()" (input)="note.set($any($event.target).value); clear('note')"
            [attr.aria-invalid]="!!err().note" />
          @if (err().note; as e) { <p class="field__error">{{ e }}</p> }
        </div>
        @if (formError(); as e) { <p class="alert field--wide" role="alert"><app-icon name="critical" [size]="16" />{{ e }}</p> }
        @if (savedMsg(); as m) { <p class="alert alert--ok field--wide" role="status"><app-icon name="check" [size]="16" />{{ m }}</p> }
        <div class="field--wide actions">
          <button type="submit" class="btn btn--primary" [disabled]="busy() || !!reading()">{{ busy() ? 'Đang lưu…' : reading() ? 'Đang đọc ảnh…' : 'Lưu lượt ' + (direction() === 'in' ? 'vào' : 'ra') }}</button>
          <button type="button" class="btn" (click)="reset()" [disabled]="busy()">Xoá form</button>
        </div>
      </form>
    </section>
  `,
})
export class GateScan {
  private readonly api = inject(GateApi);
  private readonly idInput = viewChild.required<ElementRef<HTMLInputElement>>('idInput');
  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('file');

  protected readonly genders: Gender[] = ['Nam', 'Nữ'];
  protected readonly docTypes = DOC_TYPES;
  protected readonly docType = signal<DocType>('CCCD');
  protected readonly idNumber = signal('');
  protected readonly fullName = signal('');
  protected readonly dateOfBirth = signal('');
  protected readonly gender = signal<Gender | ''>('');
  protected readonly direction = signal<Direction>('in');
  protected readonly note = signal('');

  protected readonly err = signal<Partial<Record<Field, string>>>({});
  protected readonly formError = signal<string | null>(null);
  protected readonly savedMsg = signal<string | null>(null);
  protected readonly qrMsg = signal<{ kind: 'ok' | 'warn' | 'fail'; text: string } | null>(null);
  protected readonly busy = signal(false);
  protected readonly reading = signal<'qr' | 'ocr' | null>(null);
  protected readonly dragOver = signal(false);
  /** Bỏ kết quả tra lượt cuối đã cũ khi số CCCD đổi tiếp. */
  private lookupSeq = 0;
  /** Bỏ kết quả đọc ảnh khi người dùng bấm Xoá form trong lúc chờ. */
  private readSeq = 0;

  protected onFile(ev: Event): void {
    const input = ev.target as HTMLInputElement;
    const f = input.files?.[0];
    input.value = '';
    if (f) void this.readImage(f);
  }

  protected onDrop(ev: DragEvent): void {
    ev.preventDefault();
    this.dragOver.set(false);
    const f = [...(ev.dataTransfer?.files ?? [])].find(x => x.type.startsWith('image/'));
    if (f) void this.readImage(f);
    else this.qrMsg.set({ kind: 'fail', text: 'Hãy thả một tệp ảnh.' });
  }

  protected onPaste(ev: ClipboardEvent): void {
    const f = [...(ev.clipboardData?.items ?? [])].find(i => i.type.startsWith('image/'))?.getAsFile();
    if (!f) return; // dán chữ vào ô nhập: để trình duyệt xử lý bình thường
    ev.preventDefault();
    void this.readImage(f);
  }

  /** QR trước (chính xác); không được thì OCR chữ trên thẻ (cần kiểm lại). Không điền gì thì để nhập tay. */
  private async readImage(file: Blob): Promise<void> {
    if (this.reading()) return;
    const seq = ++this.readSeq;
    const stale = () => seq !== this.readSeq;
    this.reading.set('qr');
    this.qrMsg.set(null);
    this.savedMsg.set(null);
    try {
      const text = await readQrFromFile(file);
      if (stale()) return;
      const qr = text ? parseCccdQr(text) : null;
      if (qr) {
        this.fill({ ...qr, docType: 'CCCD' });
        this.qrMsg.set({ kind: 'ok', text: 'Đã điền từ mã QR. Kiểm tra lại trước khi lưu.' });
        return;
      }
      this.reading.set('ocr');
      let ocr = parseCccdOcrAll(await ocrCardText(file));
      if (stale()) return;
      // CMND in số màu đỏ: bản thường làm bạc chữ đỏ, đọc thêm 1 lượt giữ chữ đỏ chỉ khi đã nhận ra CMND mà thiếu số.
      if (ocr.docType === 'CMND' && !ocr.idNumber) {
        ocr = mergeOcr(ocr, parseCccdOcrAll(await ocrCardText(file, true)));
        if (stale()) return;
      }
      if (!Object.keys(ocr).some(k => k !== 'docType')) {
        this.qrMsg.set({ kind: 'fail', text: READ_FAIL });
        return;
      }
      this.fill(ocr);
      this.qrMsg.set({ kind: 'warn', text: 'Không đọc được mã QR, đã điền từ chữ trên thẻ. Đối chiếu lại số, họ tên, ngày sinh với thẻ trước khi lưu.' });
    } catch {
      if (stale()) return;
      this.qrMsg.set({ kind: 'fail', text: 'Không mở hoặc không đọc được ảnh này. Hãy thử ảnh khác hoặc nhập tay.' });
    } finally {
      if (!stale()) this.reading.set(null);
    }
  }

  /** Xoá sạch 4 ô định danh (tránh lẫn 2 người) rồi điền trường đọc được; giữ Hướng, Ghi chú. Không tự hiện lỗi ô. */
  private fill(f: Partial<CardFields>): void {
    this.lookupSeq++;
    this.docType.set(f.docType ?? 'CCCD');
    this.setId('', false);
    this.fullName.set('');
    this.dateOfBirth.set('');
    this.gender.set('');
    if (f.fullName) this.fullName.set(f.fullName);
    if (f.dateOfBirth) this.dateOfBirth.set(f.dateOfBirth);
    if (f.gender) this.gender.set(f.gender);
    this.err.set({});
    this.formError.set(null);
    if (f.idNumber) this.setId(f.idNumber, false);
  }

  protected setId(raw: string, fillEmpty = true): void {
    const v = raw.replace(/\D/g, '').slice(0, 12);
    this.idNumber.set(v);
    const input = this.idInput().nativeElement;
    if (input.value !== v) input.value = v;
    this.clear('idNumber');
    if (isIdNumber(v, this.docType())) void this.lookupLast(v, fillEmpty);
  }

  protected setDocType(t: DocType): void {
    if (t === this.docType()) return;
    this.docType.set(t);
    this.clear('docType');
    this.clear('idNumber');
    // Số đã gõ trở nên hợp lệ theo loại mới (vd 9 số khi chuyển sang CMND): tra lượt cuối như khi gõ.
    if (isIdNumber(this.idNumber(), t)) void this.lookupLast(this.idNumber(), true);
  }

  /** Gợi ý hướng và điền các ô còn trống theo lượt cuối của số CCCD này. */
  private async lookupLast(id: string, fillEmpty: boolean): Promise<void> {
    const seq = ++this.lookupSeq;
    try {
      const last = await this.api.lastPass(id);
      if (seq !== this.lookupSeq || id !== this.idNumber()) return;
      this.direction.set(suggestDirection(last));
      if (!last) return;
      if (fillEmpty) {
        if (!this.fullName().trim()) this.fullName.set(last.fullName);
        if (!this.dateOfBirth() && last.dateOfBirth) this.dateOfBirth.set(last.dateOfBirth);
        if (!this.gender() && last.gender) this.gender.set(last.gender);
      }
    } catch {
      // Gợi ý là phụ: lỗi tra lượt cuối không chặn việc ghi.
    }
  }

  protected clear(f: Field): void {
    if (this.err()[f]) this.err.update(e => ({ ...e, [f]: undefined }));
    this.formError.set(null);
  }

  protected async save(): Promise<void> {
    if (this.busy() || this.reading()) return;
    this.savedMsg.set(null);
    this.formError.set(null);
    const local = validatePass({ idNumber: this.idNumber(), fullName: this.fullName(), docType: this.docType() });
    this.err.set(local);
    if (Object.keys(local).length) return;
    this.busy.set(true);
    try {
      const p = await this.api.createPass({
        idNumber: this.idNumber(),
        docType: this.docType(),
        fullName: this.fullName().trim(),
        ...(this.dateOfBirth() ? { dateOfBirth: this.dateOfBirth() } : {}),
        ...(this.gender() ? { gender: this.gender() as Gender } : {}),
        direction: this.direction(),
        ...(this.note().trim() ? { note: this.note().trim() } : {}),
      });
      this.reset();
      this.savedMsg.set(`Đã ghi lượt ${p.direction === 'in' ? 'vào' : 'ra'} của ${p.fullName} lúc ${formatAt(p.at)}.`);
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

  protected reset(): void {
    this.lookupSeq++;
    this.readSeq++;
    this.reading.set(null);
    this.idNumber.set('');
    this.idInput().nativeElement.value = '';
    this.docType.set('CCCD');
    this.fullName.set('');
    this.dateOfBirth.set('');
    this.gender.set('');
    this.direction.set('in');
    this.note.set('');
    this.err.set({});
    this.formError.set(null);
    this.savedMsg.set(null);
    this.qrMsg.set(null);
    this.fileInput().nativeElement.value = '';
    this.idInput().nativeElement.focus();
  }
}

const atFmt = new Intl.DateTimeFormat('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit', year: 'numeric', hour12: false });
/** "14:05 21/12/2026" giờ Việt Nam. */
export function formatAt(iso: string): string {
  const p = Object.fromEntries(atFmt.formatToParts(new Date(iso)).map(x => [x.type, x.value]));
  return `${p['hour']}:${p['minute']} ${p['day']}/${p['month']}/${p['year']}`;
}
