// Chạy: npx esbuild src/app/features/gate/gate-rules.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/g.mjs && node --test <tmp>/g.mjs
import { deepStrictEqual, strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import { describeChange, formatStay, isIdNumber, mergeOcr, parseCccdOcr, parseCccdOcrAll, parseCccdQr, qrDate, suggestDirection, validatePass } from './gate-rules';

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

// Chuỗi OCR tự dựng (dữ liệu giả), có nhiễu kiểu Tesseract.
describe('parseCccdOcr', () => {
  it('đọc đủ trường, tên ở dòng sau nhãn, số bị O/l', () => {
    const t = `CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM
CĂN CƯỚC CÔNG DÂN
Số / No.: OO1O99Ol2345
Họ và tên / Full name:
NGUYỄN VĂN THỬ
Ngày sinh / Date of birth: 15/03/1999
Giới tính / Sex: Nam  Quốc tịch / Nationality: Việt Nam`;
    deepStrictEqual(parseCccdOcr(t), { idNumber: '001099012345', fullName: 'NGUYỄN VĂN THỬ', dateOfBirth: '1999-03-15', gender: 'Nam' });
  });
  it('mất dấu, tên cùng dòng, giới tính Nữ, ngày có khoảng trắng', () => {
    const t = `So/No: 031 188 000 111 ~
Ho va ten / Full name: TRẦN THỊ GIẢ.
Ngay sinh/Date of birth 01 / 0l / 1988
Gioi tinh / Sex: Nữ Quoc tich / Nationality: Viet Nam`;
    deepStrictEqual(parseCccdOcr(t), { idNumber: '031188000111', fullName: 'TRẦN THỊ GIẢ', dateOfBirth: '1988-01-01', gender: 'Nữ' });
  });
  it('không bắt "Nam" của quốc tịch khi thiếu giới tính; tên viết thường bị bỏ', () => {
    const r = parseCccdOcr('Họ và tên / Full name:\nnguyen van a\nGiới tính / Sex: ?? Quốc tịch / Nationality: Việt Nam');
    deepStrictEqual(r, {});
  });
  it('rác thì rỗng; dãy 11 số hay ngày sai không nhận', () => {
    deepStrictEqual(parseCccdOcr('@@ ## \n\n xx'), {});
    deepStrictEqual(parseCccdOcr('Số: 00109901234\nNgày sinh: 31/02/1990'), {});
  });
  it('chuỗi kiểu ảnh chụp thật nền hoa văn (dữ liệu giả): rác quanh số và tên, nhãn méo', () => {
    const t = `G- Ÿ "CĂN CƯỚC SÔNG DẦN u ĐNN x ì
Am 42 001099012345 II
- Họ và tên / Fu# name' _ cm ‡
ˆ + ~Ÿ NGUYỄN VĂN THỬ ]
Ễ . Ngày sinh/ Døis ol bat: 15/03/1999 3
là "=> "Giới nh /Sex Nam Quốc tịch/ Ngoonerry: Việt Nam ..
h Cô gi tị đền ¡ e/QQ/2038`;
    deepStrictEqual(parseCccdOcr(t), { idNumber: '001099012345', fullName: 'NGUYỄN VĂN THỬ', dateOfBirth: '1999-03-15', gender: 'Nam' });
  });
  it('nhãn tên méo nặng, tên có rác ký tự lẻ phía trước', () => {
    const r = parseCccdOcr('Hạ và ml nem:\nƑ 5 Z Ï TRẦN THỊ GIẢ.');
    deepStrictEqual(r, { fullName: 'TRẦN THỊ GIẢ' });
  });
  it('không lấy tiêu đề thẻ làm họ tên', () => {
    const t = `CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM
Độc lập - Tự do - Hạnh phúc
CĂN CƯỚC CÔNG DÂN
Số / No.: 001099012345
Hạ và lên / Fu nem:
TRẦN VĂN GIẢ`;
    strictEqual(parseCccdOcr(t).fullName, 'TRẦN VĂN GIẢ');
    strictEqual(parseCccdOcr('CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM\nSố: 001099012345\nxx yy\nLÊ THỊ GIẢ').fullName, 'LÊ THỊ GIẢ'); // mất nhãn: lấy dòng chữ hoa ngay dưới số
  });
  it('giới tính bị nhiễu, nhãn quốc tịch méo: không lấy chữ Nam của Việt Nam', () => {
    strictEqual(parseCccdOcr('Giới tính / Sex: N? 0uoc tich / Natlonality: Viet Nam').gender, undefined);
  });
  it('ngày sinh thiếu dấu "/" giữa tháng và năm, hoặc dính liền 8 số', () => {
    strictEqual(parseCccdOcr('Ngày sinh / Date of birth: 13/021998///./MÔÔI').dateOfBirth, '1998-02-13');
    strictEqual(parseCccdOcr('Ngày sinh / Dote oi bước 13021998 .v').dateOfBirth, '1998-02-13');
  });
  it('năm vô lý khi mất dấu "/" thì bỏ, không điền', () => {
    strictEqual(parseCccdOcr('Ngày sinh / Date of birth: 13/0211998').dateOfBirth, undefined);
    strictEqual(parseCccdOcr('Ngày sinh / Date of birth: 1/3/021998').dateOfBirth, undefined);
  });
  it('nhãn ngày sinh méo: một bản riêng không tự đoán', () => {
    strictEqual(parseCccdOcr('Số / No: 031198005911\nNgàyenh/Deeobee: “13/02/1998 |').dateOfBirth, undefined);
  });
});

describe('parseCccdOcrAll (gộp nhiều bản OCR)', () => {
  it('nhãn méo ở mọi bản: ngày đã qua sớm nhất trên mặt trước, không lấy ngày hết hạn', () => {
    const t = `Số / No: 031198005911
Họ và tên / Full name:
ĐOÀN THỊ GIẢ
Ngàyenh/Deeobee: “13/02/1998 |
Có giá kị đồn:13/02/2038`;
    strictEqual(parseCccdOcrAll([t]).dateOfBirth, '1998-02-13');
    strictEqual(parseCccdOcrAll([t.replace('ĐOÀN THỊ GIẢ', '')]).dateOfBirth, undefined); // không đọc ra họ tên: không đoán
    strictEqual(parseCccdOcrAll(['Có giá trị đến: 13/02/2038']).dateOfBirth, undefined);
  });
  it('ảnh mặt sau (không số CCCD, không nhãn hạn dùng): không lấy ngày cấp làm ngày sinh', () => {
    const back = `Đặc điểm nhân dạng / Personal identification: Nốt ruồi
Ngày, tháng, năm / Date, month, year: 10/07/2021
CỤC TRƯỞNG CỤC CẢNH SÁT`;
    strictEqual(parseCccdOcrAll([back, back]).dateOfBirth, undefined);
  });
  it('ảnh mặt sau thẻ Căn cước 2024 (QR ở mặt sau, có nhãn hạn dùng): không lấy ngày cấp', () => {
    const back24 = `Nơi cư trú / Place of residence: Xã Giả, Hải Phòng
Ngày, tháng, năm cấp / Date of issue: 01/07/2024
Ngày, tháng, năm hết hạn / Date of expiry: 13/02/2038`;
    strictEqual(parseCccdOcrAll([back24, back24]).dateOfBirth, undefined);
  });
  it('MRZ mặt sau lộ 12 số nhưng không có họ tên theo nhãn: không đoán ngày', () => {
    const mrz = `Ngày, tháng, năm / Date, month, year: 10/07/2021
IDVNM0981234567 031198005911 <<5`;
    strictEqual(parseCccdOcrAll([mrz]).dateOfBirth, undefined);
  });
  it('thẻ hết hạn: ngày đọc theo nhãn ở bản sau thắng ngày đoán từ bản trước', () => {
    const gray = 'Số / No: 031198005911\nNgàyenh/Deeobee: 1B/O2/I99B\nCó giá trị đến: 13/02/2024';
    const bin = 'Số / No: 031198005911\nNgày sinh / Date of birth: 13/02/1998\nCó giá trị đến: 13/02/2024';
    strictEqual(parseCccdOcrAll([gray, bin]).dateOfBirth, '1998-02-13');
  });
});

// v1.27: CMND mặt trước (dữ liệu giả, tên và số bịa). Không đọc nguyên quán, nơi thường trú.
describe('parseCccdOcr: CMND', () => {
  const cmnd9 = `CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM
Độc lập - Tự do - Hạnh phúc
GIẤY CHỨNG MINH NHÂN DÂN
SỐ 031234567
Họ tên NGUYỄN VĂN GIẢ
Sinh ngày 04-12-1993
Nguyên quán Xã Giả, Huyện Thử, Hải Phòng
Nơi ĐKHK thường trú Số 9 Đường Giả, Hải Phòng`;
  it('tiêu đề, số 9 số, họ tên cùng dòng nhãn, sinh ngày dạng gạch ngang, không giới tính, không địa chỉ', () => {
    const r = parseCccdOcr(cmnd9);
    deepStrictEqual(r, { docType: 'CMND', idNumber: '031234567', fullName: 'NGUYỄN VĂN GIẢ', dateOfBirth: '1993-12-04' });
    strictEqual(/Hải Phòng|Giả, Huyện|Đường/.test(JSON.stringify(r)), false);
  });
  it('mất dấu, số dính O/l, tên dài xuống dòng', () => {
    const t = `GIAY CHUNG MINH NHAN DAN
SO O3l234567 ~
Ho ten TRẦN THỊ THANH
HƯƠNG GIẢ ]
Sinh ngay 1-2-1990
Nguyen quan Xa Gia`;
    deepStrictEqual(parseCccdOcr(t), { docType: 'CMND', idNumber: '031234567', fullName: 'TRẦN THỊ THANH HƯƠNG GIẢ', dateOfBirth: '1990-02-01' });
  });
  it('CMND 12 số có giới tính', () => {
    const t = `CHỨNG MINH NHÂN DÂN
Số: 031099001122
Họ và tên: LÊ VĂN THỬ
Ngày sinh: 15/03/1999
Giới tính: Nam Dân tộc: Kinh`;
    deepStrictEqual(parseCccdOcr(t), { docType: 'CMND', idNumber: '031099001122', fullName: 'LÊ VĂN THỬ', dateOfBirth: '1999-03-15', gender: 'Nam' });
  });
  it('không lấy tiêu đề CMND làm họ tên khi mất nhãn', () => {
    strictEqual(parseCccdOcr('GIẤY CHỨNG MINH NHÂN DÂN\nSố 031234567\nxx\nPHẠM VĂN GIẢ').fullName, 'PHẠM VĂN GIẢ');
  });
  it('thẻ CCCD: dãy 9 số không nhận, không có docType', () => {
    deepStrictEqual(parseCccdOcr('CĂN CƯỚC CÔNG DÂN\nSố / No: 031234567'), {});
  });
  it('CCCD có họ tên giống tiêu đề CMND: vẫn là CCCD, giữ đúng tên', () => {
    for (const name of ['CHUNG MINH NHẬT', 'CHUNG MINH NHÂN', 'TRẦN MINH NHÂN DÂN']) {
      const t = `CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM
CĂN CƯỚC CÔNG DÂN
Số / No.: 001099012345
Họ và tên / Full name:
${name}
Ngày sinh / Date of birth: 15/03/1999`;
      deepStrictEqual(parseCccdOcr(t), { idNumber: '001099012345', fullName: name, dateOfBirth: '1999-03-15' }, name);
      // Mất cả tiêu đề "Căn cước": tên vẫn ở dưới dòng số nên không bị coi là tiêu đề CMND.
      deepStrictEqual(parseCccdOcr(t.replace('CĂN CƯỚC CÔNG DÂN\n', '')), { idNumber: '001099012345', fullName: name, dateOfBirth: '1999-03-15' }, name);
    }
  });
  it('tiêu đề CMND có rác OCR hai đầu vẫn nhận; có chữ Căn cước thì không', () => {
    strictEqual(parseCccdOcr('G- Ÿ GIẤY CHỨNG MINH NHÂN DÂN ~ ]\nSỐ 031234567').docType, 'CMND');
    strictEqual(parseCccdOcr('CĂN CƯỚC CÔNG DÂN\nCHỨNG MINH NHÂN DÂN\nSố 031234567').docType, undefined);
  });
  it('parseCccdOcrAll giữ docType qua các bản', () => {
    strictEqual(parseCccdOcrAll(['xx', cmnd9]).docType, 'CMND');
    strictEqual(mergeOcr({ idNumber: '031234567' }, { docType: 'CMND' }).docType, 'CMND');
  });
});

describe('validatePass, isIdNumber theo loại giấy', () => {
  it('CCCD đúng 12 số; 9 số gợi ý chọn CMND', () => {
    deepStrictEqual(validatePass({ idNumber: '001099012345', fullName: 'A', docType: 'CCCD' }), {});
    strictEqual(validatePass({ idNumber: '031234567', fullName: 'A', docType: 'CCCD' }).idNumber?.includes('CMND'), true);
    strictEqual(isIdNumber('031234567', 'CCCD'), false);
  });
  it('CMND 9 hoặc 12 số', () => {
    deepStrictEqual(validatePass({ idNumber: '031234567', fullName: 'A', docType: 'CMND' }), {});
    deepStrictEqual(validatePass({ idNumber: '031099001122', fullName: 'A', docType: 'CMND' }), {});
    deepStrictEqual(Object.keys(validatePass({ idNumber: '0312345678', fullName: 'A', docType: 'CMND' })), ['idNumber']);
    strictEqual(isIdNumber('031234567', 'CMND'), true);
    strictEqual(isIdNumber('03123456', 'CMND'), false);
  });
});

// Tesseract chạy 2 lần: ảnh xám (giữ dấu, số nhỏ) và ảnh nhị phân (đọc được dòng nhãn mờ). Ảnh xám ưu tiên.
describe('mergeOcr', () => {
  it('lấy trường của bản đầu, bản sau chỉ lấp chỗ trống', () => {
    deepStrictEqual(
      mergeOcr({ idNumber: '031198005911', fullName: 'ĐOÀN THỊ GIẢ', dateOfBirth: '1998-02-13' },
        { idNumber: '031498005911', fullName: 'ĐOÀN THỊ GIẮ', dateOfBirth: '1998-02-03', gender: 'Nữ' }),
      { idNumber: '031198005911', fullName: 'ĐOÀN THỊ GIẢ', dateOfBirth: '1998-02-13', gender: 'Nữ' });
    deepStrictEqual(mergeOcr({}, {}), {});
  });
});

describe('describeChange', () => {
  it('nhãn tiếng Việt, Vào/Ra, giá trị trống', () => {
    strictEqual(describeChange("direction: 'in' → 'out'"), 'Hướng: Vào → Ra');
    strictEqual(describeChange("note: '' → 'Giao hàng'"), 'Ghi chú: (trống) → Giao hàng');
    strictEqual(describeChange("fullName: 'A' → 'B'"), 'Họ tên: A → B');
    strictEqual(describeChange('lạ'), 'lạ');
    strictEqual(describeChange("loại giấy: 'CCCD' → 'CMND'"), 'Loại giấy: CCCD → CMND');
  });
});
