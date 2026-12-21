/**
 * Đọc mã QR từ một ảnh trong trình duyệt. Ảnh không gửi đi đâu, không lưu: chỉ vẽ vào canvas tạm rồi bỏ.
 * Thử vài cỡ thu nhỏ và góc xoay vì QR trên CCCD nhỏ so với ảnh chụp cả thẻ.
 */
export async function readQrFromFile(file: Blob): Promise<string | null> {
  // Nạp jsqr khi cần: chỉ màn ghi lượt dùng, không làm nặng lần mở trang.
  const { default: jsQR } = await import('jsqr');
  const bmp = await createImageBitmap(file);
  try {
    const longest = Math.max(bmp.width, bmp.height);
    const sizes = [1600, 1000, 2400, 700].map(s => Math.min(1, s / longest));
    const tried = new Set<number>();
    for (const scale of sizes) {
      if (tried.has(scale)) continue;
      tried.add(scale);
      for (const rot of [0, 90, 180, 270]) {
        const text = decode(jsQR, bmp, scale, rot);
        if (text) return text;
      }
    }
    return null;
  } finally {
    bmp.close();
  }
}

type JsQr = typeof import('jsqr').default;

function decode(jsQR: JsQr, bmp: ImageBitmap, scale: number, rot: number): string | null {
  const w = Math.max(1, Math.round(bmp.width * scale));
  const h = Math.max(1, Math.round(bmp.height * scale));
  const swap = rot % 180 !== 0;
  const canvas = document.createElement('canvas');
  canvas.width = swap ? h : w;
  canvas.height = swap ? w : h;
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return null;
  ctx.translate(canvas.width / 2, canvas.height / 2);
  ctx.rotate((rot * Math.PI) / 180);
  ctx.drawImage(bmp, -w / 2, -h / 2, w, h);
  const img = ctx.getImageData(0, 0, canvas.width, canvas.height);
  return jsQR(img.data, img.width, img.height, { inversionAttempts: 'attemptBoth' })?.data ?? null;
}
