/** Снимаем только холст, без элементов управления. */
export function capturePhoto(canvas: HTMLCanvasElement) {
  return new Promise<Blob>((resolve, reject) =>
    canvas.toBlob((blob) => {
      if (blob) resolve(blob);
      else reject(new Error("Не удалось получить кадр"));
    }, "image/png"),
  );
}
export async function savePhoto(canvas: HTMLCanvasElement) {
  const blob = await capturePhoto(canvas);
  const link = document.createElement("a");
  link.download = "HomeVision.png";
  link.href = URL.createObjectURL(blob);
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}
