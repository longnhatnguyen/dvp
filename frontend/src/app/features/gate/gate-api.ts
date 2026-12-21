import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Direction, DocType, Gender } from './gate-rules';

/** Contract v1.21: một lượt vào/ra. `at` là giờ server lúc lưu (ISO). */
/** v1.25: một lần sửa lượt. */
export interface PassEditDto {
  reason: string;
  editedBy: string;
  editedAt: string;
  changes: string[];
}

export interface PassDto {
  id: number;
  idNumber: string;
  /** v1.27: loại giấy; lượt cũ là `CCCD`. */
  docType: DocType;
  fullName: string;
  dateOfBirth: string | null;
  gender: Gender | null;
  direction: Direction;
  note: string | null;
  at: string;
  recordedBy: string;
  /** v1.24: lý do, người, giờ sửa gần nhất; null khi chưa sửa. */
  editReason: string | null;
  editedBy: string | null;
  editedAt: string | null;
}

/** `GET /passes/last`: chỉ đủ để gợi ý hướng và tự điền (không có ghi chú, người ghi). */
export type LastPass = Pick<PassDto, 'direction' | 'at' | 'fullName' | 'dateOfBirth' | 'gender' | 'docType'>;

export interface CreatePass {
  idNumber: string;
  /** v1.27: luôn gửi (server coi thiếu là `CCCD`). */
  docType: DocType;
  fullName: string;
  dateOfBirth?: string;
  gender?: Gender;
  direction: Direction;
  note?: string;
}

export interface UpdatePass extends CreatePass {
  editReason: string;
}

export interface PassPage {
  items: PassDto[];
  total: number;
}

export interface PassQuery {
  idNumber: string;
  /** '' = tất cả. */
  gender: string;
  direction: string;
  from: string;
  to: string;
  page: number;
  pageSize: number;
}

export interface GateStats {
  from: string;
  to: string;
  totalIn: number;
  totalOut: number;
  people: number;
  insideNow: number;
  avgStayMinutes: number | null;
  byDay: { date: string; in: number; out: number }[];
}

const BASE = '/api/gate';
/** v1.27: tra đúng số khi đủ 9 (CMND) hoặc 12 số (CCCD, CMND 12 số). */
export const EXACT_ID_RE = /^(\d{9}|\d{12})$/;

@Injectable({ providedIn: 'root' })
export class GateApi {
  private readonly http = inject(HttpClient);
  /** Tăng mỗi lần ghi lượt: lịch sử và thống kê đang mở tự tải lại, không cần F5. */
  private readonly saved = signal(0);

  async createPass(body: CreatePass): Promise<PassDto> {
    const pass = await firstValueFrom(this.http.post<PassDto>(`${BASE}/passes`, body));
    this.saved.update(n => n + 1);
    return pass;
  }
  async updatePass(id: number, body: UpdatePass): Promise<PassDto> {
    const pass = await firstValueFrom(this.http.put<PassDto>(`${BASE}/passes/${id}`, body));
    this.saved.update(n => n + 1);
    return pass;
  }
  /** v1.25: các lần sửa của lượt, mới trước. */
  passEdits(id: number): Promise<PassEditDto[]> {
    return firstValueFrom(this.http.get<PassEditDto[]>(`${BASE}/passes/${id}/edits`));
  }
  /** 204 (chưa có lượt nào) thành null. */
  async lastPass(idNumber: string): Promise<LastPass | null> {
    const res = await firstValueFrom(this.http.get<LastPass>(`${BASE}/passes/last`, { params: { idNumber }, observe: 'response' }));
    return res.status === 204 ? null : res.body;
  }
  passesResource(query: () => PassQuery | undefined) {
    return httpResource<PassPage>(() => {
      this.saved();
      const q = query();
      if (!q) return undefined;
      const params: Record<string, string | number> = { from: q.from, to: q.to, page: q.page, pageSize: q.pageSize };
      // Đủ 9 hoặc 12 số: tra đúng 1 số giấy (v1.27); còn lại: tìm theo một phần số giấy hoặc họ tên (contract v1.22).
      if (q.gender) params['gender'] = q.gender;
      if (q.direction) params['direction'] = q.direction;
      if (q.idNumber) params[EXACT_ID_RE.test(q.idNumber) ? 'idNumber' : 'q'] = q.idNumber;
      return { url: `${BASE}/passes`, params };
    });
  }
  statsResource(range: () => { from: string; to: string } | undefined) {
    return httpResource<GateStats>(() => {
      this.saved();
      const r = range();
      return r ? { url: `${BASE}/stats`, params: r } : undefined;
    });
  }
}
