import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toProblem } from '../../core/auth-rules';
import { formatNumber } from '../../core/format';
import { NormKey, OpsTargets, PlanKey } from '../../core/models';
import { Icon } from '../../shared/icon';
import { formatVnDateTime, loadError, problemMessage } from '../admin/admin-api';
import {
  NORM_KEYS, PLAN_KEYS, TARGET_YEAR_MAX, TARGET_YEAR_MIN, changedCells, normalizeTargets, parseTarget, targetText, yearTotal,
} from './ops-rules';

type CellKey = `${PlanKey}.${number}` | NormKey;
const MONTHS = Array.from({ length: 12 }, (_, i) => i);

function currentYear(): number {
  return Number(new Intl.DateTimeFormat('en', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric' }).format(new Date()));
}

/**
 * Kế hoạch và định mức (contract v1.19 mục 20.5), quyền `data.targets`. Một năm: 12 tháng × 2 loại kế hoạch, cộng 4
 * định mức dùng chung. Ô trống là chưa nhập (lưu là null, màn Điều hành ghi "Chưa nhập …"), không phải 0.
 * Ô nhập giữ dạng chuỗi để gõ tự do ("12.500", "25,5"); kiểm khi gõ, chỉ báo lỗi sau lần bấm Lưu hoặc khi rời ô.
 */
@Component({
  selector: 'app-targets-page',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: '../admin/admin-shared.scss',
  template: `
    <div class="page-head">
      <h1>Kế hoạch và định mức</h1>
      @if (saved(); as s) { <span class="page-head__period">{{ lastChange(s) }}</span> }
      @if (res.isLoading()) { <span class="page-head__busy" role="status"><span class="spinner" aria-hidden="true"></span>Đang tải…</span> }
    </div>
    <p class="tg-lead">Số nhập ở đây dùng cho màn Điều hành Container và Điều hành Ô tô ngay sau khi lưu. Ô để trống là chưa nhập.</p>

    <div class="tg-year">
      <label for="tg-year">Năm</label>
      <select id="tg-year" class="input" [value]="year()" [disabled]="dirty() || busy()" (change)="year.set(+$any($event.target).value)"
        [attr.aria-describedby]="dirty() ? 'tg-year-hint' : null">
        @for (y of years; track y) { <option [value]="y" [selected]="y === year()">{{ y }}</option> }
      </select>
      @if (dirty()) { <span class="tg-hint" id="tg-year-hint">Lưu hoặc bỏ thay đổi để đổi năm.</span> }
    </div>

    <p class="tg-notice" role="status">@if (notice()) { <app-icon name="good" [size]="16" />{{ notice() }} }</p>

    @if (!saved() && failure(); as f) {
      <div class="card error-box" role="alert">
        <app-icon [name]="f.forbidden ? 'lock' : 'critical'" [size]="22" />
        <div><b>{{ f.forbidden ? 'Không có quyền sửa kế hoạch và định mức' : 'Không tải được kế hoạch và định mức' }}</b><p>{{ f.message }}</p></div>
        @if (f.retry) { <button type="button" class="btn" (click)="res.reload()"><app-icon name="refresh" [size]="16" />Thử lại</button> }
      </div>
    } @else if (!saved()) {
      <div class="card" aria-busy="true" aria-label="Đang tải kế hoạch và định mức"><div class="skel-block" style="height: 420px"></div></div>
    } @else {
      <form class="tg" novalidate (submit)="$event.preventDefault(); submit()">
        <section class="card tg-card" aria-labelledby="tg-plan-title">
          <h2 class="card__title" id="tg-plan-title">Kế hoạch sản lượng năm {{ year() }}</h2>
          <div class="table-wrap">
            <table class="data-table tg-table">
              <thead>
                <tr>
                  <th scope="col">Tháng</th>
                  @for (p of plans; track p.key) { <th scope="col" class="num">{{ p.label }}<span class="th-unit">{{ p.unit }}</span></th> }
                </tr>
              </thead>
              <tbody>
                @for (m of months; track m) {
                  <tr>
                    <th scope="row">Tháng {{ m + 1 }}</th>
                    @for (p of plans; track p.key) {
                      @let k = p.key + '.' + m;
                      <td class="num">
                        <input class="input tg-input" inputmode="decimal" autocomplete="off" [id]="'tg-' + k" [value]="text()[k]"
                          [attr.aria-label]="p.label + ', tháng ' + (m + 1) + ' (' + p.unit + ')'"
                          [attr.aria-invalid]="!!shown()[k]" [attr.aria-describedby]="shown()[k] ? 'tg-' + k + '-err' : null"
                          (input)="setText(k, $any($event.target).value)" (blur)="touch(k)" />
                        @if (shown()[k]; as e) { <p class="field__error tg-err" [id]="'tg-' + k + '-err'">{{ e }}</p> }
                      </td>
                    }
                  </tr>
                }
              </tbody>
              <tfoot>
                <tr>
                  <th scope="row">Cả năm</th>
                  @for (p of plans; track p.key) { <td class="num">{{ totalText(p.key) }}</td> }
                </tr>
              </tfoot>
            </table>
          </div>
        </section>

        <section class="card tg-card" aria-labelledby="tg-norm-title">
          <h2 class="card__title" id="tg-norm-title">Định mức (dùng chung mọi năm)</h2>
          <div class="tg-norms">
            @for (n of norms; track n.key) {
              <div class="field tg-field">
                <label class="field__label" [for]="'tg-' + n.key">{{ n.label }}</label>
                <div class="tg-unit">
                  <input class="input tg-input" inputmode="decimal" autocomplete="off" [id]="'tg-' + n.key" [value]="text()[n.key]"
                    [attr.aria-invalid]="!!shown()[n.key]" [attr.aria-describedby]="'tg-' + n.key + '-hint' + (shown()[n.key] ? ' tg-' + n.key + '-err' : '')"
                    (input)="setText(n.key, $any($event.target).value)" (blur)="touch(n.key)" />
                  <span>{{ n.unit }}</span>
                </div>
                <p class="field__hint" [id]="'tg-' + n.key + '-hint'">{{ n.hint }}</p>
                @if (shown()[n.key]; as e) { <p class="field__error" [id]="'tg-' + n.key + '-err'"><app-icon name="critical" [size]="16" />{{ e }}</p> }
              </div>
            }
          </div>
        </section>

        @if (formError(); as e) { <div class="form-alert form-alert--critical" role="alert"><app-icon name="critical" [size]="18" /><p>{{ e }}</p></div> }
        <div class="tg-foot">
          @if (dirty()) { <span class="tg-hint">{{ changed() }} ô chưa lưu</span> }
          <button type="button" class="btn" [disabled]="!dirty() || busy()" (click)="reset()">Bỏ thay đổi</button>
          <button type="submit" class="btn btn--primary" [disabled]="!dirty() || busy()">{{ busy() ? 'Đang lưu…' : 'Lưu' }}</button>
        </div>
      </form>
    }
  `,
  styles: `
    :host { display: block; }
    .tg-lead { margin: -8px 0 12px; font-size: 14px; color: var(--text-2); }
    .tg-year { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; margin-bottom: 4px; font-size: 14px; font-weight: 600; }
    .tg-year select { width: 120px; }
    .tg-hint { font-size: 13px; font-weight: 500; color: var(--text-2); }
    .tg-notice { display: flex; align-items: center; gap: 6px; min-height: 20px; margin: 4px 0 8px; font-size: 13px; color: var(--good-text); }
    .tg { display: grid; gap: var(--gap); max-width: 880px; }
    .tg-card { display: grid; gap: 12px; }
    .tg-table { min-width: 460px; }
    .tg-table td { vertical-align: top; }
    .th-unit { display: block; font-size: 11px; font-weight: 500; color: var(--text-3); }
    .tg-input { width: 100%; max-width: 160px; text-align: right; font-variant-numeric: tabular-nums; }
    .tg-err { margin: 4px 0 0; font-size: 12px; text-align: left; }
    .tg-norms { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 320px), 1fr)); gap: 4px 24px; }
    .tg-field { margin-bottom: 8px; }
    .tg-unit { display: flex; align-items: center; gap: 8px; color: var(--text-2); font-size: 14px; .tg-input { width: 140px; } }
    .tg-foot { display: flex; align-items: center; justify-content: flex-end; flex-wrap: wrap; gap: 12px; }
    .table-wrap { overflow-x: auto; }
  `,
})
export class TargetsPage {
  private readonly http = inject(HttpClient);

  protected readonly plans = PLAN_KEYS;
  protected readonly norms = NORM_KEYS;
  protected readonly months = MONTHS;
  protected readonly years = Array.from({ length: Math.min(TARGET_YEAR_MAX, currentYear() + 2) - TARGET_YEAR_MIN + 1 }, (_, i) => TARGET_YEAR_MIN + i).reverse();

  protected readonly year = signal(currentYear());
  protected readonly res = httpResource<OpsTargets>(() => ({ url: '/api/targets', params: { year: this.year() } }));

  /** Bản đã lưu của năm đang xem (đã chuẩn hoá đủ 12 tháng, 4 định mức). */
  protected readonly saved = signal<OpsTargets | null>(null);
  /** Chuỗi trong từng ô. */
  protected readonly text = signal<Record<string, string>>({});
  private readonly touched = signal<ReadonlySet<string>>(new Set());
  protected readonly submitted = signal(false);
  protected readonly serverErrors = signal<Record<string, string>>({});
  protected readonly busy = signal(false);
  protected readonly notice = signal('');
  protected readonly formError = signal<string | null>(null);

  protected readonly failure = computed(() => {
    const err = this.res.error();
    return err ? loadError(err) : null;
  });

  constructor() {
    // Nạp bản của năm vừa chọn. Đổi năm bị khoá khi có thay đổi chưa lưu, nên không ghi đè chỗ đang sửa.
    effect(() => {
      if (!this.res.hasValue()) return;
      const t = normalizeTargets({ ...this.res.value(), year: this.res.value().year ?? untracked(this.year) });
      untracked(() => this.fill(t));
    });
  }

  private fill(t: OpsTargets): void {
    const text: Record<string, string> = {};
    for (const p of PLAN_KEYS) for (const m of MONTHS) text[`${p.key}.${m}`] = targetText(t.plans[p.key][m]);
    for (const n of NORM_KEYS) text[n.key] = targetText(t.norms[n.key]);
    this.saved.set(t);
    this.text.set(text);
    this.touched.set(new Set());
    this.submitted.set(false);
    this.serverErrors.set({});
  }

  /** Bản nháp đọc từ các ô; ô sai giữ giá trị cũ để đếm thay đổi (lỗi vẫn chặn nút Lưu). */
  private readonly parsed = computed(() => {
    const s = this.saved();
    const text = this.text();
    const errors: Record<string, string> = {};
    if (!s) return { draft: null, errors };
    const read = (key: string, old: number | null) => {
      const r = parseTarget(text[key] ?? '');
      if (r.error) errors[key] = r.error;
      return r.error ? old : r.value;
    };
    const draft: OpsTargets = {
      year: s.year,
      plans: {
        container_teu_plan: MONTHS.map(m => read(`container_teu_plan.${m}`, s.plans.container_teu_plan[m])),
        roro_units_plan: MONTHS.map(m => read(`roro_units_plan.${m}`, s.plans.roro_units_plan[m])),
      },
      norms: {
        container_bph: read('container_bph', s.norms.container_bph),
        gate_minutes: read('gate_minutes', s.norms.gate_minutes),
        roro_uph: read('roro_uph', s.norms.roro_uph),
        roro_yard_capacity: read('roro_yard_capacity', s.norms.roro_yard_capacity),
      },
    };
    return { draft, errors };
  });

  protected readonly changed = computed(() => {
    const s = this.saved(), d = this.parsed().draft;
    return s && d ? changedCells(s, d) : 0;
  });
  /** Có ô đổi hoặc có ô gõ sai (ô sai cũng là thay đổi chưa lưu). */
  protected readonly dirty = computed(() => this.changed() > 0 || Object.keys(this.parsed().errors).length > 0);

  /** Lỗi hiện cạnh ô: sau khi rời ô hoặc bấm Lưu; lỗi của máy chủ luôn hiện. */
  protected readonly shown = computed(() => {
    const errs = this.parsed().errors;
    const out: Record<string, string> = { ...this.serverErrors() };
    for (const [k, v] of Object.entries(errs)) if (this.submitted() || this.touched().has(k)) out[k] = v;
    return out;
  });

  protected setText(key: string, value: string): void {
    this.text.update(t => ({ ...t, [key]: value }));
    this.notice.set('');
    if (this.serverErrors()[key]) {
      const next = { ...this.serverErrors() };
      delete next[key];
      this.serverErrors.set(next);
    }
  }

  protected touch(key: string): void {
    if (!this.touched().has(key)) this.touched.set(new Set([...this.touched(), key]));
  }

  protected totalText(key: PlanKey): string {
    const total = yearTotal(this.parsed().draft?.plans[key] ?? []);
    return total == null ? 'Chưa nhập' : formatNumber(total, Number.isInteger(total) ? 0 : 2);
  }

  protected lastChange(s: OpsTargets): string {
    return s.updatedAt ? `Sửa lần cuối ${formatVnDateTime(s.updatedAt)}${s.updatedBy ? ` · ${s.updatedBy}` : ''}` : 'Chưa nhập lần nào';
  }

  protected reset(): void {
    const s = this.saved();
    if (s) this.fill(s);
    this.formError.set(null);
  }

  protected async submit(): Promise<void> {
    const draft = this.parsed().draft;
    if (this.busy() || !draft) return;
    this.submitted.set(true);
    this.formError.set(null);
    this.notice.set('');
    const first = Object.keys(this.parsed().errors)[0];
    if (first) {
      document.getElementById(`tg-${first}`)?.focus();
      return;
    }
    this.busy.set(true);
    try {
      const saved = await firstValueFrom(this.http.put<OpsTargets>('/api/targets', draft));
      const t = normalizeTargets({ ...saved, year: saved.year ?? draft.year });
      this.fill(t);
      this.res.set(t);
      this.notice.set(`Đã lưu kế hoạch và định mức năm ${t.year}. Màn Điều hành dùng số mới ngay.`);
    } catch (err) {
      const p = toProblem(err);
      // `errors.<key>` (20.5); kế hoạch theo tháng có thể là `container_teu_plan[3]` hoặc `container_teu_plan.3`.
      const fe: Record<string, string> = {};
      for (const [key, msgs] of Object.entries(p.errors)) {
        const m = /^([a-z_]+?)(?:\[(\d+)\]|\.(\d+))?$/i.exec(key.replace(/^(plans|norms)\./i, ''));
        const base = m?.[1] as CellKey | undefined;
        const idx = m?.[2] ?? m?.[3];
        const cell = idx != null ? `${base}.${idx}` : base;
        if (cell && (this.text()[cell] !== undefined)) fe[cell] = msgs.join(' ');
      }
      this.serverErrors.set(fe);
      if (!(p.status === 400 && Object.keys(fe).length)) this.formError.set(problemMessage(p));
    } finally {
      this.busy.set(false);
    }
  }
}
