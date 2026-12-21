import { ChangeDetectionStrategy, Component, OnInit, inject, input, output, signal } from '@angular/core';
import { loadError } from '../admin/admin-api';
import { AdminDialog } from '../admin/admin-dialog';
import { GateApi, PassDto, PassEditDto } from './gate-api';
import { describeChange } from './gate-rules';
import { formatAt } from './gate-scan';

/** Các lần sửa của một lượt (contract v1.25), mới nhất trước. Chỉ xem. */
@Component({
  selector: 'app-gate-edits',
  imports: [AdminDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss', './gate.scss'],
  styles: '.edits { padding-left: 18px; display: grid; gap: 12px; } .edits ul { margin: 4px 0 0; padding-left: 16px; } .edits p { margin: 0; }',
  template: `
    <app-admin-dialog #dlg heading="Lịch sử sửa" (closed)="closed.emit()">
      <p class="muted">{{ pass().fullName }} · {{ pass().idNumber }} · ghi lúc {{ formatAt(pass().at) }}</p>
      @if (error(); as e) {
        <p class="alert" role="alert">{{ e }}</p>
      } @else if (edits(); as list) {
        @if (list.length === 0) { <p class="muted">Chưa có lần sửa nào.</p> }
        <ol class="edits">
          @for (e of list; track $index) {
            <li>
              <p><strong>{{ e.reason }}</strong></p>
              <small class="edited">{{ e.editedBy }} · {{ formatAt(e.editedAt) }}</small>
              @if (e.changes.length) {
                <ul>@for (c of e.changes; track $index) { <li>{{ describe(c) }}</li> }</ul>
              } @else { <small class="muted">Không có chi tiết thay đổi.</small> }
            </li>
          }
        </ol>
      } @else {
        <p class="muted" aria-live="polite">Đang tải…</p>
      }
      <div actions><button type="button" class="btn" (click)="dlg.close()">Đóng</button></div>
    </app-admin-dialog>
  `,
})
export class GateEdits implements OnInit {
  private readonly api = inject(GateApi);
  readonly pass = input.required<PassDto>();
  readonly closed = output<void>();
  protected readonly formatAt = formatAt;
  protected readonly describe = describeChange;
  protected readonly edits = signal<PassEditDto[] | null>(null);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      this.edits.set(await this.api.passEdits(this.pass().id));
    } catch (e) {
      this.error.set(loadError(e).message);
    }
  }
}
