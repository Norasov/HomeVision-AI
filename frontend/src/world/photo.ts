import { notice } from "../api";
/** Сохраняет готовый кадр с холста. Обработка изображения в нём уже есть. */
export const savePhoto = (canvas: HTMLCanvasElement) =>
  new Promise<void>((done) =>
    canvas.toBlob((blob) => {
      if (blob) {
        const a = document.createElement("a");
        a.download = "HomeVision.png";
        a.href = URL.createObjectURL(blob);
        a.click();
        setTimeout(() => URL.revokeObjectURL(a.href), 1000);
      } else notice("Браузер не смог сохранить снимок");
      done();
    }, "image/png"),
  );
