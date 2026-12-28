// The original portrait clip stays intact. Only its ambient background is enlarged.
export function playFilm(
  video: HTMLVideoElement,
  background: HTMLCanvasElement | null,
  finish: () => void,
) {
  const motion = matchMedia("(prefers-reduced-motion: reduce)");
  const context = background?.getContext("2d");
  let disposed = false;
  let frame = 0;
  let lastTime = -1;
  function paint() {
    if (disposed || !background) return;
    if (video.readyState >= 2 && video.currentTime - lastTime >= 1 / 15) {
      context?.drawImage(video, 0, 0, background.width, background.height);
      lastTime = video.currentTime;
    }
    frame = requestAnimationFrame(paint);
  }
  motion.addEventListener("change", finish);
  video.muted = true;
  video
    .play()
    .then(paint)
    .catch(() => {
      if (!disposed) finish();
    });
  return () => {
    disposed = true;
    cancelAnimationFrame(frame);
    motion.removeEventListener("change", finish);
    video.pause();
  };
}
