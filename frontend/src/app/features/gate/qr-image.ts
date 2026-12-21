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

/** Đọc mã QR. Thử ảnh gốc, rồi vài cỡ và vùng cắt (QR CCCD nằm góc trên phải mặt trước). */
export async function readQrFromFile(file: Blob): Promise<string | null> {
  const { readBarcodes } = await zxing();
  const opts = { formats: ['QRCode' as const], tryHarder: true, tryRotate: true, tryInvert: true, tryDownscale: true, maxNumberOfSymbols: 1 };
  const bmp = await createImageBitmap(file);
  try {
    const W = bmp.width, H = bmp.height;
    // [x, y, w, h] theo tỉ lệ ảnh: cả ảnh, nửa phải, góc trên phải, giữa.
    const crops: [number, number, number, number][] = [[0, 0, 1, 1], [0.45, 0, 0.55, 1], [0.55, 0, 0.45, 0.6], [0.2, 0.2, 0.6, 0.6]];
    for (const target of [1600, 2400, 1000]) {
      for (const [cx, cy, cw, ch] of crops) {
        const sw = W * cw, sh = H * ch;
        const scale = Math.min(target / Math.max(sw, sh), 3);
        const img = draw(bmp, cx * W, cy * H, sw, sh, scale);
        if (!img) continue;
        const hit = (await readBarcodes(img, opts)).find(r => r.isValid && r.text);
        if (hit) return hit.text;
      }
    }
    return null;
  } finally {
    bmp.close();
  }
}

/** Đọc chữ trên thẻ bằng Tesseract (tiếng Việt). Chậm (vài giây đến vài chục giây), chỉ gọi khi QR thất bại. */
export async function ocrCardText(file: Blob): Promise<string> {
  const { createWorker } = await import('tesseract.js');
  const bmp = await createImageBitmap(file);
  let canvas: HTMLCanvasElement;
  try {
    canvas = preprocess(bmp);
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
    const { data } = await worker.recognize(canvas);
    return data.text;
  } finally {
    await worker?.terminate().catch(() => {});
  }
}

function draw(bmp: ImageBitmap, sx: number, sy: number, sw: number, sh: number, scale: number): ImageData | null {
  const w = Math.max(1, Math.round(sw * scale)), h = Math.max(1, Math.round(sh * scale));
  const canvas = document.createElement('canvas');
  canvas.width = w;
  canvas.height = h;
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return null;
  ctx.drawImage(bmp, sx, sy, sw, sh, 0, 0, w, h);
  return ctx.getImageData(0, 0, w, h);
}

/** Xám hoá, giãn tương phản theo phân vị 2%–98%, phóng to nếu ảnh nhỏ. */
function preprocess(bmp: ImageBitmap): HTMLCanvasElement {
  const longest = Math.max(bmp.width, bmp.height);
  const scale = longest < 2000 ? Math.min(2000 / longest, 3) : Math.min(1, 3000 / longest);
  const w = Math.round(bmp.width * scale), h = Math.round(bmp.height * scale);
  const canvas = document.createElement('canvas');
  canvas.width = w;
  canvas.height = h;
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return canvas;
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(bmp, 0, 0, w, h);
  const img = ctx.getImageData(0, 0, w, h);
  const d = img.data;
  const hist = new Uint32Array(256);
  for (let i = 0; i < d.length; i += 4) {
    const g = Math.round(0.299 * d[i] + 0.587 * d[i + 1] + 0.114 * d[i + 2]);
    d[i] = g;
    hist[g]++;
  }
  const n = w * h;
  let lo = 0, hi = 255, acc = 0;
  for (; lo < 255 && (acc += hist[lo]) < n * 0.02; lo++);
  acc = 0;
  for (; hi > 0 && (acc += hist[hi]) < n * 0.02; hi--);
  const range = Math.max(1, hi - lo);
  for (let i = 0; i < d.length; i += 4) {
    const v = Math.max(0, Math.min(255, ((d[i] - lo) * 255) / range));
    d[i] = d[i + 1] = d[i + 2] = v;
  }
  ctx.putImageData(img, 0, 0);
  return canvas;
}
