import { LIMITS } from "@/domain/limits.js";
import { topicService } from "@/services/topic-service.js";
import { parseTopicBlocks } from "@/utils/topic-import-parser.js";
import { computed, ref } from "vue";

const TOO_MUCH_DATA_MESSAGE = "Too much data, import fewer topics.";

const SERVER_TOPIC_FIELD = /^topics\[(\d+)\]\.(.+)$/;
const QUESTION_FIELD_PREFIX = /^questions\[(\d+)\]\./;

/**
 * @typedef {Object} TopicImportPreviewTopic - One row of the preview table: a topic parsed from the paste
 * @property {number} id - Its position in the sheet, from 0
 * @property {string} title
 * @property {string | null} description
 * @property {{ questionNumber: number, cost: number | null, text: string, answer: string,
 *   comment: string | null }[]} questions
 * @property {number} totalCost
 * @property {string[]} errors - The parser's errors, fixed at paste time; empty when the topic is valid
 * @property {boolean} isStandard - Whether it has 5 questions with costs adding up to 150
 */

/** @typedef {import("@/utils/error.js").ServiceResult} ServiceResult */

/**
 * The state, rules and actions of the topic import screen (`TopicImportView.vue`): previewing topics pasted from the
 * topics sheet, ticking which to import, and importing them.
 *
 * It takes no inputs: the screen reads no route params, query, props or store. It uses no component APIs, so the view
 * reads the clipboard and passes the rows to `applyPastedRows`, and reacts to what `importSelected` returns with the
 * toast and navigation.
 *
 * @example
 * const vm = reactive(useTopicImportViewModel());
 * useUnsavedChangesGuard(() => vm.isDirty);
 *
 * @returns {{
 *   preview: import("vue").Ref<{ topics: TopicImportPreviewTopic[], skippedCount: number } | null>,
 *   isAuthor: import("vue").Ref<boolean>,
 *   expandedRows: import("vue").Ref<Object>,
 *   isImporting: import("vue").Ref<boolean>,
 *   serverErrors: import("vue").Ref<Record<number, string[]>>,
 *   formError: import("vue").Ref<string | null>,
 *   topics: import("vue").ComputedRef<TopicImportPreviewTopic[]>,
 *   validTopics: import("vue").ComputedRef<TopicImportPreviewTopic[]>,
 *   tickedCount: import("vue").ComputedRef<number>,
 *   allTicked: import("vue").ComputedRef<boolean>,
 *   someTicked: import("vue").ComputedRef<boolean>,
 *   showLimitMessage: import("vue").ComputedRef<boolean>,
 *   isDirty: import("vue").ComputedRef<boolean>,
 *   applyPastedRows: (rows: string[][]) => void,
 *   clear: () => void,
 *   importSelected: () => Promise<ServiceResult | null>,
 *   isValid: (topic: TopicImportPreviewTopic) => boolean,
 *   isTicked: (topic: TopicImportPreviewTopic) => boolean,
 *   canTick: (topic: TopicImportPreviewTopic) => boolean,
 *   setTicked: (topic: TopicImportPreviewTopic, ticked: boolean) => void,
 *   setAllTicked: (ticked: boolean) => void,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `preview` is the parsed paste, null before a paste and after `clear`. `isAuthor` is bound to the author
 *   checkbox and sent with the import. `expandedRows` is bound to the preview table's expanded rows. `isImporting` is
 *   set while importing. `serverErrors` holds the server's messages for each topic row, by topic id, and `formError`
 *   the banner for the rest.
 *
 *   Derived: `topics` are the preview's topics, empty without a preview, and `validTopics` those without parse errors.
 *   `tickedCount` is how many are ticked. `allTicked` is whether as many as can be are ticked (all valid topics, up to
 *   the import limit), and `someTicked` whether some but not all are. `showLimitMessage` is whether there are more
 *   valid topics than one import takes. `isDirty` is whether there's a preview with at least one topic.
 *
 *   Actions:
 *   - `applyPastedRows` replaces the preview with the topics parsed from the pasted rows, as the view reads them with
 *     `parseClipboardTable(..., { keepBlankRows: true })`, clearing ticks, expanded rows and messages, then ticks valid
 *     topics in sheet order up to the limit.
 *   - `clear` removes the preview, ticks, expanded rows and messages.
 *   - `importSelected` imports the ticked topics, in sheet order. It resolves to null without a request when none
 *     are ticked. Otherwise it resolves to the service envelope, after clearing the preview on success, or after
 *     setting `serverErrors` and `formError` on failure.
 *   - `isValid`, `isTicked` and `canTick` read a topic's state; invalid topics can't be ticked, and nor can more
 *     topics once the limit is reached. `setTicked` ticks or unticks one topic, and `setAllTicked` ticks more topics
 *     in sheet order up to the limit, or unticks them all.
 */
export function useTopicImportViewModel() {
  // The parsed paste: `{ topics, skippedCount }`, each topic with an `id` (its position in the sheet); null before
  // a paste
  const preview = ref(null);
  const tickedIds = ref(new Set());
  const isAuthor = ref(true);
  const expandedRows = ref({});
  const isImporting = ref(false);
  // The server's messages for each topic row, by topic id
  const serverErrors = ref({});
  const formError = ref(null);

  const topics = computed(() => preview.value?.topics ?? []);
  const isValid = (topic) => topic.errors.length === 0;
  const validTopics = computed(() => topics.value.filter(isValid));
  const tickedCount = computed(() => tickedIds.value.size);
  const selectableCount = computed(() => Math.min(validTopics.value.length, LIMITS.topics.importMax));
  const isAtLimit = computed(() => tickedCount.value >= LIMITS.topics.importMax);
  const showLimitMessage = computed(() => validTopics.value.length > LIMITS.topics.importMax);

  const allTicked = computed(() => tickedCount.value > 0 && tickedCount.value === selectableCount.value);
  const someTicked = computed(() => tickedCount.value > 0 && !allTicked.value);

  // A preview that hasn't been imported yet is lost on leaving the page
  const isDirty = computed(() => topics.value.length > 0);

  // Ticks valid topics in sheet order, after the ones already ticked, until the limit
  const tickUpToLimit = (ticked) => {
    for (const topic of validTopics.value) {
      if (ticked.size >= LIMITS.topics.importMax) break;
      ticked.add(topic.id);
    }
    return ticked;
  };

  const resetResult = () => {
    serverErrors.value = {};
    formError.value = null;
  };

  const clear = () => {
    preview.value = null;
    tickedIds.value = new Set();
    expandedRows.value = {};
    resetResult();
  };

  const applyPastedRows = (rows) => {
    const { topics: parsedTopics, skippedCount } = parseTopicBlocks(rows);

    clear();
    preview.value = { topics: parsedTopics.map((topic, id) => ({ ...topic, id })), skippedCount };
    tickedIds.value = tickUpToLimit(new Set());
  };

  const isTicked = (topic) => tickedIds.value.has(topic.id);

  // Invalid topics can't be ticked, and nor can more topics once the limit is reached
  const canTick = (topic) => isValid(topic) && (isTicked(topic) || !isAtLimit.value);

  const setTicked = (topic, ticked) => {
    const next = new Set(tickedIds.value);
    if (ticked && canTick(topic)) {
      next.add(topic.id);
    } else {
      next.delete(topic.id);
    }
    tickedIds.value = next;
  };

  const setAllTicked = (ticked) => {
    tickedIds.value = ticked ? tickUpToLimit(new Set(tickedIds.value)) : new Set();
  };

  // Numbers questions as the expanded row's # column does
  const toRowMessage = (field, message) => {
    const match = QUESTION_FIELD_PREFIX.exec(field);
    return match ? `Question ${Number(match[1]) + 1}: ${message}` : message;
  };

  // Places each `topics[i]…` error on the topic it came from (`i` indexes the submitted topics); the rest go above
  // the list
  const applyFailure = (result, submittedIds) => {
    if (result.status === 413) {
      formError.value = TOO_MUCH_DATA_MESSAGE;
      return;
    }

    const byTopic = {};
    const otherMessages = [];
    for (const [field, messages] of Object.entries(result.errors ?? {})) {
      const match = SERVER_TOPIC_FIELD.exec(field);
      const topicId = match ? submittedIds[Number(match[1])] : undefined;
      if (topicId === undefined) {
        otherMessages.push(...messages);
        continue;
      }
      byTopic[topicId] = [...(byTopic[topicId] ?? []), ...messages.map((message) => toRowMessage(match[2], message))];
    }

    serverErrors.value = byTopic;
    formError.value = [...new Set([result.error, ...otherMessages])].join(" ");
  };

  const importSelected = async () => {
    const ticked = topics.value.filter(isTicked);
    if (ticked.length === 0) return null;

    isImporting.value = true;
    resetResult();

    try {
      const result = await topicService.importTopics({
        isAuthor: isAuthor.value,
        topics: ticked.map(({ title, description, questions }) => ({ title, description, questions })),
      });

      if (result.success) {
        // Imported, so there's nothing left to lose on leaving
        clear();
      } else {
        applyFailure(
          result,
          ticked.map((topic) => topic.id),
        );
      }
      return result;
    } finally {
      isImporting.value = false;
    }
  };

  return {
    preview,
    isAuthor,
    expandedRows,
    isImporting,
    serverErrors,
    formError,
    topics,
    validTopics,
    tickedCount,
    allTicked,
    someTicked,
    showLimitMessage,
    isDirty,
    applyPastedRows,
    clear,
    importSelected,
    isValid,
    isTicked,
    canTick,
    setTicked,
    setAllTicked,
  };
}
