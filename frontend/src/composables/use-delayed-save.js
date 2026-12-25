import { onBeforeUnmount } from "vue";

const SAVE_DELAY_MS = 1000;

/**
 * Save a burst of small changes, such as taps on the row arrows, with one request once they stop. Call it from the
 * `setup` of a component; a save still waiting when the component goes away runs at once.
 * @template T
 * @param {() => Promise<T>} save - Saves everything changed so far
 * @returns {{ schedule: () => void, flush: () => Promise<T | null> }} - `schedule` saves a second after its last
 *   call. `flush` runs a waiting save at once and resolves to its result, or to null when none waits; call it before
 *   an action that the waiting changes have to reach the server ahead of.
 */
export function useDelayedSave(save) {
  let timer = null;

  const flush = async () => {
    if (timer === null) return null;

    clearTimeout(timer);
    timer = null;
    return save();
  };

  const schedule = () => {
    clearTimeout(timer);
    timer = setTimeout(flush, SAVE_DELAY_MS);
  };

  onBeforeUnmount(flush);

  return { schedule, flush };
}
