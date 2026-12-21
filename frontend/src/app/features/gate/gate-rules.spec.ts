// Chạy: npx esbuild src/app/features/gate/gate-rules.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/g.mjs && node --test <tmp>/g.mjs
import { deepStrictEqual, strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import { formatStay, parseCccdQr, qrDate, suggestDirection, validatePass } from './gate-rules';

describe('parseCccdQr', () => {
  it('đọc đủ trường, bỏ địa chỉ', () => {
    const r = parseCccdQr('001099012345|123456789|Nguyễn  Văn An|15031999|Nam|Số 1 Lê Lợi, Hải Phòng|01022021');
    deepStrictEqual(r, { idNumber: '001099012345', fullName: 'Nguyễn Văn An', dateOfBirth: '1999-03-15', gender: 'Nam' });
    strictEqual(JSON.stringify(r).includes('Lê Lợi'), false);
  });
  it('CMND cũ trống, giới tính Nữ', () => {
    deepStrictEqual(parseCccdQr('031188000111||Trần Thị Bình|01011988|Nữ|HP|01012022'),
      { idNumber: '031188000111', fullName: 'Trần Thị Bình', dateOfBirth: '1988-01-01', gender: 'Nữ' });
  });
  it('ngày sinh sai thì để trống, giới tính lạ thì trống', () => {
    deepStrictEqual(parseCccdQr('031188000111||A B|31021990|Khác|x|y'), { idNumber: '031188000111', fullName: 'A B', dateOfBirth: '', gender: '' });
  });
  it('không phải QR CCCD thì null', () => {
    strictEqual(parseCccdQr('https://example.com'), null);
    strictEqual(parseCccdQr('12345|x|Tên|01011990|Nam|a|b'), null);
    strictEqual(parseCccdQr('001099012345|x||01011990|Nam|a|b'), null);
  });
});

describe('qrDate, suggestDirection, validatePass, formatStay', () => {
  it('qrDate', () => {
    strictEqual(qrDate('29022000'), '2000-02-29');
    strictEqual(qrDate('29022001'), '');
    strictEqual(qrDate('1999'), '');
  });
  it('lượt cuối vào thì gợi ý Ra, còn lại Vào', () => {
    strictEqual(suggestDirection({ direction: 'in' }), 'out');
    strictEqual(suggestDirection({ direction: 'out' }), 'in');
    strictEqual(suggestDirection(null), 'in');
  });
  it('validatePass', () => {
    deepStrictEqual(validatePass({ idNumber: '001099012345', fullName: 'A' }), {});
    deepStrictEqual(Object.keys(validatePass({ idNumber: '0010', fullName: ' ' })), ['idNumber', 'fullName']);
  });
  it('formatStay', () => {
    strictEqual(formatStay(null), '—');
    strictEqual(formatStay(45), '45 phút');
    strictEqual(formatStay(120), '2 giờ');
    strictEqual(formatStay(95.4), '1 giờ 35 phút');
  });
});
