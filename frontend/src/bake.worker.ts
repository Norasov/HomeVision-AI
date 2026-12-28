import { bake, type BakeJob } from "./bake";
// Новое задание отменяет прежнее: между проходами поток читает сообщения.
let current = 0;
onmessage = async (e: MessageEvent<{ id: number; job: BakeJob }>) => {
  const { id, job } = e.data;
  current = id;
  // Сначала грубый расчёт меньше чем за секунду, затем точный. Показываются только готовые.
  for (const [n, plan] of [
    { ...job, cell: 0.18, rays: 16, passes: 3 },
    job,
  ].entries())
    for (const step of bake(plan)) {
      if (step.done) postMessage({ id, ...step, done: n === 1 });
      await new Promise((next) => setTimeout(next));
      if (current !== id) return;
    }
};
