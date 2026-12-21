/**
 * Đọc CCCD từ một ảnh trong trình duyệt. Ảnh không gửi đi đâu, không lưu: chỉ vẽ vào canvas tạm rồi bỏ.
 * File .wasm, worker và dữ liệu chữ Việt tự host ở /ocr (angular.json assets + public/ocr), không gọi CDN.
 */

/** Đường dẫn tuyệt đối tới thư mục tài nguyên đọc ảnh, theo base href của app. */
const ocrUrl = (p: string) => new URL(`ocr/${p}`, document.baseURI).href;

let zxingReady: Promise<typeof import('zxing-wasm/reader')> | null = null;
function zxing() {
  zxingReady ??= import('zxing-wasm/reader').then(m => {
    m.prepareZXingModule({ overrides: { locateFile: (path: string, prefix: string) => (path.endsWith('.wasm') ? ocrUrl(path) : prefix + path) } });
    return m;
  });
  return zxingReady;
}

/**
 * Đọc mã QR. Ảnh lớn: thử cả ảnh và vài vùng cắt ở cỡ vừa. Ảnh nhỏ (QR chỉ vài chục px): phóng to vùng cắt ×3–×5,
 * có/không làm mượt, thêm bản nhị phân hoá Otsu, và thử các binarizer của zxing.
 */
export async function readQrFromFile(file: Blob): Promise<string | null> {
  const { readBarcodes } = await zxing();
  const base = { formats: ['QRCode' as const], tryHarder: true, tryRotate: true, tryInvert: true, tryDownscale: true, maxNumberOfSymbols: 1 };
  const binarizers = ['LocalAverage', 'GlobalHistogram'] as const;
  const bmp = await createImageBitmap(file);
  try {
    const W = bmp.width, H = bmp.height;
    // [x, y, w, h] theo tỉ lệ ảnh: cả ảnh, góc trên phải (vị trí QR mặt trước CCCD), nửa phải, giữa.
    const crops: [number, number, number, number][] = [[0, 0, 1, 1], [0.6, 0, 0.4, 0.45], [0.5, 0, 0.5, 0.6], [0.45, 0, 0.55, 1], [0.2, 0.2, 0.6, 0.6]];
    const tryImg = async (img: ImageData | null) => {
      if (!img) return null;
      for (const binarizer of binarizers) {
        const hit = (await readBarcodes(img, { ...base, binarizer })).find(r => r.isValid && r.text);
        if (hit) return hit.text;
      }
      return null;
    };
    // Giới hạn thời gian: zxing chạy trên luồng chính, ảnh không có QR không được làm đứng trang trước khi sang OCR.
    const deadline = performance.now() + 4000;
    for (const [cx, cy, cw, ch] of crops) {
      const sw = W * cw, sh = H * ch, longest = Math.max(sw, sh);
      // Ảnh lớn: đưa về ~1600px. Ảnh nhỏ: phóng to ×3..×5 (tối đa ~2400px).
      const scales = longest >= 800 ? [Math.min(1, 1600 / longest)] : [3, 4, 5].map(k => Math.min(k, 2400 / longest));
      for (const scale of new Set(scales)) {
        for (const smooth of [true, false]) {
          if (performance.now() > deadline) return null;
          const img = draw(bmp, cx * W, cy * H, sw, sh, scale, smooth);
          const text = (await tryImg(img)) ?? (img ? await tryImg(otsu(img)) : null);
          if (text) return text;
          if (scale <= 1) break; // thu nhỏ thì làm mượt hay không như nhau
        }
      }
    }
    return null;
  } finally {
    bmp.close();
  }
}

/** Nhị phân hoá theo ngưỡng Otsu (trả bản sao đen trắng). */
function otsu(src: ImageData): ImageData {
  const d = new Uint8ClampedArray(src.data);
  const hist = new Float64Array(256);
  const n = d.length / 4;
  for (let i = 0; i < d.length; i += 4) {
    const g = (0.299 * d[i] + 0.587 * d[i + 1] + 0.114 * d[i + 2]) | 0;
    d[i] = g;
    hist[g]++;
  }
  let sum = 0;
  for (let t = 0; t < 256; t++) sum += t * hist[t];
  let sumB = 0, wB = 0, best = 0, thr = 128;
  for (let t = 0; t < 256; t++) {
    wB += hist[t];
    if (!wB) continue;
    const wF = n - wB;
    if (!wF) break;
    sumB += t * hist[t];
    const diff = sumB / wB - (sum - sumB) / wF;
    const between = wB * wF * diff * diff;
    if (between > best) { best = between; thr = t; }
  }
  for (let i = 0; i < d.length; i += 4) d[i] = d[i + 1] = d[i + 2] = d[i] > thr ? 255 : 0;
  return new ImageData(d, src.width, src.height);
}

/**
 * Đọc chữ trên thẻ bằng Tesseract (tiếng Việt), trên 2 bản ảnh: xám (giữ dấu và số nhỏ, vd "NHÀN" không thành "NHẮN")
 * rồi nhị phân (đọc được dòng nhãn mờ trên nền hoa văn). Trả chữ theo thứ tự đó. Chậm, chỉ gọi khi QR thất bại.
 * `red`: lấy kênh tối nhất thay vì sáng nhất, để chữ đỏ (số CMND) thành đậm thay vì bị bạc đi. Chỉ gọi khi đã nhận ra
 * CMND mà chưa đọc được số.
 */
export async function ocrCardText(file: Blob, red = false): Promise<string[]> {
  const { createWorker } = await import('tesseract.js');
  const bmp = await createImageBitmap(file);
  let canvases: HTMLCanvasElement[];
  try {
    canvases = preprocess(bmp, red);
  } finally {
    bmp.close();
  }
  let worker: Awaited<ReturnType<typeof createWorker>> | null = null;
  try {
    // Lỗi lúc tạo (vd 404 dữ liệu chữ) vẫn có thể để lại worker: tesseract tự terminate khi reject, còn lại terminate ở finally.
    worker = await createWorker('vie', 1, {
      workerPath: ocrUrl('worker.min.js'),
      corePath: ocrUrl('core'),
      langPath: ocrUrl('lang'),
      workerBlobURL: false,
    });
    const texts: string[] = [];
    for (const c of canvases) texts.push((await worker.recognize(c)).data.text);
    return texts;
  } finally {
    await worker?.terminate().catch(() => {});
  }
}

function draw(bmp: ImageBitmap, sx: number, sy: number, sw: number, sh: number, scale: number, smooth = true): ImageData | null {
  const w = Math.max(1, Math.round(sw * scale)), h = Math.max(1, Math.round(sh * scale));
  const canvas = document.createElement('canvas');
  canvas.width = w;
  canvas.height = h;
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return null;
  ctx.imageSmoothingEnabled = smooth;
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(bmp, sx, sy, sw, sh, 0, 0, w, h);
  return ctx.getImageData(0, 0, w, h);
}

/**
 * Chuẩn bị ảnh cho OCR: phóng ảnh nhỏ lên ~2400px; lấy kênh sáng nhất (max R,G,B) để nền hoa văn màu bị bạc đi
 * mà chữ đen vẫn đậm; giãn tương phản → bản xám. Từ bản xám nhị phân hoá thích nghi (so với trung bình cục bộ)
 * để bỏ hoa văn → bản nhị phân. Nhị phân hoá làm méo dấu tiếng Việt và số nhỏ, nên trả cả 2: [xám, nhị phân].
 */
function preprocess(bmp: ImageBitmap, red = false): HTMLCanvasElement[] {
  const longest = Math.max(bmp.width, bmp.height);
  const scale = longest < 2400 ? Math.min(2400 / longest, 6) : Math.min(1, 3000 / longest);
  const w = Math.round(bmp.width * scale), h = Math.round(bmp.height * scale);
  const canvas = document.createElement('canvas');
  canvas.width = w;
  canvas.height = h;
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return [canvas];
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(bmp, 0, 0, w, h);
  const img = ctx.getImageData(0, 0, w, h);
  const d = img.data, n = w * h;
  const g = new Uint8ClampedArray(n);
  const hist = new Uint32Array(256);
  for (let p = 0, i = 0; p < n; p++, i += 4) {
    g[p] = red ? Math.min(d[i], d[i + 1], d[i + 2]) : Math.max(d[i], d[i + 1], d[i + 2]);
    hist[g[p]]++;
  }
  let lo = 0, hi = 255, acc = 0;
  for (; lo < 255 && (acc += hist[lo]) < n * 0.01; lo++);
  acc = 0;
  for (; hi > 0 && (acc += hist[hi]) < n * 0.01; hi--);
  const range = Math.max(1, hi - lo);
  for (let p = 0; p < n; p++) g[p] = ((g[p] - lo) * 255) / range;
  const gray = document.createElement('canvas');
  gray.width = w;
  gray.height = h;
  const gctx = gray.getContext('2d');
  if (gctx) {
    const gi = gctx.createImageData(w, h);
    for (let p = 0, i = 0; p < n; p++, i += 4) {
      gi.data[i] = gi.data[i + 1] = gi.data[i + 2] = g[p];
      gi.data[i + 3] = 255;
    }
    gctx.putImageData(gi, 0, 0);
  }
  // Trung bình cục bộ bằng ảnh tích phân, cửa sổ ~1/40 cạnh dài.
  const integ = new Float64Array((w + 1) * (h + 1));
  for (let y = 0; y < h; y++) {
    let row = 0;
    for (let x = 0; x < w; x++) {
      row += g[y * w + x];
      integ[(y + 1) * (w + 1) + x + 1] = integ[y * (w + 1) + x + 1] + row;
    }
  }
  const r = Math.max(8, Math.round(Math.max(w, h) / 40));
  for (let y = 0; y < h; y++) {
    const y0 = Math.max(0, y - r), y1 = Math.min(h, y + r + 1);
    for (let x = 0; x < w; x++) {
      const x0 = Math.max(0, x - r), x1 = Math.min(w, x + r + 1);
      const s = integ[y1 * (w + 1) + x1] - integ[y0 * (w + 1) + x1] - integ[y1 * (w + 1) + x0] + integ[y0 * (w + 1) + x0];
      const mean = s / ((x1 - x0) * (y1 - y0));
      const v = g[y * w + x] < mean * 0.8 ? 0 : 255;
      const i = (y * w + x) * 4;
      d[i] = d[i + 1] = d[i + 2] = v;
    }
  }
  ctx.putImageData(img, 0, 0);
  return gctx ? [gray, canvas] : [canvas];
}
