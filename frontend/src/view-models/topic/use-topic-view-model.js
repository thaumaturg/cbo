import { topicService } from "@/services/topic-service.js";
import { tournamentTopicsService } from "@/services/tournament-topics-service.js";
import { clientFailure, toFormFailure } from "@/utils/error.js";
import { useTopicAuthors } from "@/view-models/topic/use-topic-authors.js";
import { useTopicQuestions } from "@/view-models/topic/use-topic-questions.js";
import { computed, ref } from "vue";

// The topic's own VeeFields, which show the server's errors for the same API fields
export const TOPIC_FIELDS = ["title", "description"];

const createEmptyFormData = () => ({
  title: "",
  description: "",
});

/**
 * @typedef {Object} TopicQuestionRow - One row of the questions table
 * @property {string | null} id - Null until the question is saved
 * @property {number} questionNumber - From 1, in table order
 * @property {number | null} cost
 * @property {string} text
 * @property {string} answer
 * @property {string} comment
 */

/**
 * @typedef {"text" | "answer" | "comment" | "cost"} TopicQuestionField - A cell of a questions table row
 */

/**
 * @typedef {{ success: true, data: Object } | { success: false, error: string, message: string,
 *   errors: Record<string, string[]>, status?: number }} ServiceResult - The service envelope (see `utils/error.js`)
 */

/**
 * The state, rules and actions of the topic screen (`TopicView.vue`): creating a topic, editing one the current user
 * owns, and viewing one they co-author or open through a tournament. Built from `useTopicQuestions` and
 * `useTopicAuthors`.
 *
 * It uses no component APIs, so the view reacts to what the actions return: toasts, navigation, focus, and the
 * title and description errors, which go to VeeValidate through `setErrors(toFormErrors(result.errors,
 * TOPIC_FIELDS))`. It loads nothing by itself; the view calls `load` whenever the route's topic changes.
 *
 * @example
 * const vm = reactive(
 *   useTopicViewModel({
 *     topicId: () => route.params.id ?? null,
 *     tournamentId: () => (route.name === "tournament-topic" ? route.params.tournamentId : null),
 *     currentUsername: () => authStore.userName,
 *   }),
 * );
 * useUnsavedChangesGuard(() => vm.isDirty);
 *
 * @param {Object} inputs - The screen's inputs, as getters so that the view model follows them
 * @param {() => string | null} inputs.topicId - The topic's id; null on /topics/new
 * @param {() => string | null} inputs.tournamentId - The tournament the topic is viewed through, else null. When set,
 *   the topic is only ever viewed.
 * @param {() => string | null} inputs.currentUsername - The signed-in user's username. A new topic starts with them
 *   as its author, and they're its owner until a saved topic says otherwise.
 * @returns {{
 *   topic: import("vue").Ref<Object | null>,
 *   formData: import("vue").Ref<{ title: string, description: string }>,
 *   questions: import("vue").Ref<TopicQuestionRow[]>,
 *   isLoading: import("vue").Ref<boolean>,
 *   formStatus: import("vue").Ref<"idle" | "loading" | "error">,
 *   isDeleting: import("vue").Ref<boolean>,
 *   generalError: import("vue").Ref<string | null>,
 *   newAuthorUsername: import("vue").Ref<string>,
 *   addAuthorError: import("vue").Ref<string | null>,
 *   authorErrors: import("vue").Ref<Record<number, string>>,
 *   authorListError: import("vue").Ref<string | null>,
 *   isEditMode: import("vue").ComputedRef<boolean>,
 *   isTournamentTopic: import("vue").ComputedRef<boolean>,
 *   isCoAuthoredTopic: import("vue").ComputedRef<boolean>,
 *   isOthersTopic: import("vue").ComputedRef<boolean>,
 *   readOnly: import("vue").ComputedRef<boolean>,
 *   isContentLocked: import("vue").ComputedRef<boolean>,
 *   contentReadOnly: import("vue").ComputedRef<boolean>,
 *   contentDisabled: import("vue").ComputedRef<boolean>,
 *   isBusy: import("vue").ComputedRef<boolean>,
 *   isFormProcessing: import("vue").ComputedRef<boolean>,
 *   showTournaments: import("vue").ComputedRef<boolean>,
 *   lockingTournaments: import("vue").ComputedRef<{ id: string, title: string }[]>,
 *   ownerUsername: import("vue").ComputedRef<string | null>,
 *   ownerIsListed: import("vue").ComputedRef<boolean>,
 *   canAddAuthor: import("vue").ComputedRef<boolean>,
 *   authorRows: import("vue").ComputedRef<{ username: string, authorIndex: number }[]>,
 *   addedUsernames: import("vue").ComputedRef<string[]>,
 *   canAddQuestion: import("vue").ComputedRef<boolean>,
 *   canRemoveQuestion: import("vue").ComputedRef<boolean>,
 *   totalCost: import("vue").ComputedRef<number>,
 *   totalCostError: import("vue").ComputedRef<string | null>,
 *   questionCountError: import("vue").ComputedRef<string | null>,
 *   isDirty: import("vue").ComputedRef<boolean>,
 *   load: () => Promise<ServiceResult | undefined>,
 *   save: () => Promise<ServiceResult | null>,
 *   remove: () => Promise<ServiceResult>,
 *   applyPastedTopic: (pasted: { title: string, description?: string, questions: Object[] }) => void,
 *   addQuestion: () => void,
 *   removeQuestion: (index: number) => void,
 *   onCellUpdate: (index: number, field: TopicQuestionField, value: unknown) => void,
 *   onCellBlur: (index: number, field: TopicQuestionField) => void,
 *   getFieldError: (index: number, field: TopicQuestionField) => string | null,
 *   hasFieldError: (index: number, field: TopicQuestionField) => boolean,
 *   validateAllQuestions: () => boolean,
 *   pickAuthor: (friend: { username: string }) => void,
 *   addOwner: () => void,
 *   addAuthorByUsername: () => void,
 *   removeAuthor: (authorIndex: number) => void,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `topic` is the topic as last loaded or saved (null on /topics/new). `formData` is bound to the title and
 *   description VeeFields. `formStatus` is "loading" while saving and "error" after a failed save, when
 *   `generalError` holds the banner for the messages not shown under a field, if any. `newAuthorUsername` is bound to
 *   the add-by-username box and `addAuthorError` is its error. `authorErrors` holds the server's errors per author,
 *   keyed by `authorRows[].authorIndex`, and `authorListError` its error for the list as a whole.
 *
 *   Derived: `readOnly` is true for someone else's topic (`isOthersTopic`: a co-authored or tournament topic).
 *   `contentReadOnly` adds a played or locked topic (`isContentLocked`, ADR-0017), whose authors can still change, and
 *   `contentDisabled` adds `isBusy` (saving or deleting). `showTournaments` is whether to show the topic's
 *   tournaments; `lockingTournaments` are the ones locking it. `ownerUsername` is the topic's owner, or the current
 *   user for a new topic. `authorRows` lists the authors by username. `addedUsernames` is whom the friend picker
 *   leaves out. `isDirty` is whether anything changed since the last load or save; authors compare as a set.
 *
 *   Actions:
 *   - `load` shows the route's topic. It resolves to undefined without a request on /topics/new, after resetting to
 *     the empty form, or when the topic is already shown, for example right after creating it. Otherwise it resolves
 *     to the service envelope, or to a `clientFailure` when the call throws. On failure the view goes back.
 *   - `save` creates or updates the topic. It resolves to null when nothing reached the server: either a question
 *     check failed and the question errors are shown, or the call threw and `generalError` says so. Otherwise it
 *     resolves to the service envelope, after showing the saved topic and marking it clean on success, or after
 *     setting `formStatus`, `generalError` and the question and author errors on failure.
 *   - `remove` deletes `topic`, with `isDeleting` set meanwhile, and resolves to the service envelope. On success it
 *     marks the screen clean, so leaving it doesn't ask first.
 *   - `applyPastedTopic` replaces the title, description and questions with a topic parsed from the clipboard,
 *     keeping the ids of the rows the pasted questions land on.
 *   - The question actions edit, validate and read the errors of the questions table's cells; `validateAllQuestions`
 *     shows every question error and returns whether there were none. The author actions add and remove authors.
 */
export function useTopicViewModel({ topicId, tournamentId, currentUsername }) {
  const isEditMode = computed(() => !!topicId());

  // A topic of a tournament, opened from it by someone who may not own it: only ever viewed
  const isTournamentTopic = computed(() => !!tournamentId());

  // The topic as last loaded or saved; null on /topics/new
  const topic = ref(null);

  // A topic the current user co-authors but doesn't own: only its owner may change it
  const isCoAuthoredTopic = computed(() => !isTournamentTopic.value && !!topic.value && !topic.value.isOwner);
  // Someone else's topic, so Delete isn't the current user's to use
  const isOthersTopic = computed(() => isTournamentTopic.value || isCoAuthoredTopic.value);

  // Only the owner brings a topic to tournaments, so co-authors and tournament viewers don't see where it went
  const showTournaments = computed(() => isEditMode.value && !isOthersTopic.value && !!topic.value);

  // Someone else's topic can't be changed at all
  const readOnly = computed(() => isOthersTopic.value);
  // A played topic, or one a tournament locks, has its content locked and can't be deleted, but its owner can still
  // change its authors (ADR-0017)
  const isContentLocked = computed(() => isEditMode.value && !!topic.value?.isContentLocked);
  const contentReadOnly = computed(() => readOnly.value || isContentLocked.value);
  // The tournaments that lock it that the current user takes part in; the owner takes part in all of them
  const lockingTournaments = computed(() => topic.value?.lockingTournaments ?? []);

  const formData = ref(createEmptyFormData());

  const formStatus = ref("idle"); // idle | loading | error
  const generalError = ref(null);
  const isLoading = ref(false);
  const isDeleting = ref(false);

  const {
    questions,
    canAddQuestion,
    canRemoveQuestion,
    addQuestion,
    removeQuestion,
    totalCost,
    totalCostError,
    questionCountError,
    validateAllQuestions,
    getFieldError,
    hasFieldError,
    onCellBlur,
    onCellUpdate,
    resetQuestions,
    applyPastedQuestions,
    applyQuestionServerErrors,
  } = useTopicQuestions();

  const {
    authors,
    newAuthorUsername,
    addAuthorError,
    authorErrors,
    authorListError,
    canAddAuthor,
    ownerUsername,
    ownerIsListed,
    authorRows,
    addedUsernames,
    pickAuthor,
    addOwner,
    addAuthorByUsername,
    removeAuthor,
    resetAuthors,
    applyAuthorServerErrors,
  } = useTopicAuthors({ topic: () => topic.value, currentUsername });

  // Authors compare as a set, so removing someone and adding them back isn't a change
  const serializeState = () =>
    JSON.stringify({
      formData: formData.value,
      questions: questions.value,
      authors: authors.value.map((author) => author.username.toLowerCase()).sort(),
    });

  // The state as last loaded or saved, to compare the current state against
  const savedState = ref(serializeState());
  const isDirty = computed(() => serializeState() !== savedState.value);

  const markClean = () => {
    savedState.value = serializeState();
  };

  const isFormProcessing = computed(() => formStatus.value === "loading");
  const isBusy = computed(() => isFormProcessing.value || isDeleting.value);
  // Locked while saving too, since a successful save repopulates the form from the response
  const contentDisabled = computed(() => contentReadOnly.value || isBusy.value);

  // Shows the saved topic, or the empty form when `savedTopic` is null, and marks it clean
  const applyTopic = (savedTopic) => {
    topic.value = savedTopic;

    formData.value = savedTopic
      ? {
          title: savedTopic.title,
          description: savedTopic.description || "",
        }
      : createEmptyFormData();

    resetQuestions(savedTopic?.questions);
    resetAuthors(savedTopic);

    formStatus.value = "idle";
    generalError.value = null;
    markClean();
  };

  const load = async () => {
    if (!isEditMode.value) {
      applyTopic(null);
      return;
    }

    // Already shown, for example right after creating it
    if (topic.value?.id === topicId()) return;

    isLoading.value = true;
    try {
      const result = isTournamentTopic.value
        ? await tournamentTopicsService.getTournamentTopic(tournamentId(), topicId())
        : await topicService.getTopicById(topicId());
      if (result.success) {
        applyTopic(result.data);
      }
      return result;
    } catch (error) {
      console.error("Error fetching topic:", error);
      return clientFailure("Could not load the topic. Please try again.");
    } finally {
      isLoading.value = false;
    }
  };

  // A whole topic, in the bulk import's format, pasted over the title, description and questions
  const applyPastedTopic = (pasted) => {
    formData.value.title = pasted.title;
    formData.value.description = pasted.description ?? "";
    applyPastedQuestions(pasted.questions);
  };

  const save = async () => {
    if (!validateAllQuestions()) {
      generalError.value = null;
      return null;
    }

    formStatus.value = "loading";
    generalError.value = null;

    try {
      const questionsToSend = questions.value.map((q) => ({
        ...(q.id && { id: q.id }),
        questionNumber: q.questionNumber,
        cost: q.cost,
        text: q.text.trim(),
        answer: q.answer.trim(),
        comment: q.comment?.trim() || null,
      }));

      const topicData = {
        title: formData.value.title,
        description: formData.value.description?.trim() || null,
        questions: questionsToSend,
        authors: authors.value.map((author) => ({ username: author.username })),
      };

      const isCreating = !isEditMode.value;
      const result = isCreating
        ? await topicService.createTopic(topicData)
        : await topicService.updateTopic(topicId(), topicData);

      if (result.success) {
        // Repopulate from the response, so new questions get their ids and the next save keeps them
        applyTopic(result.data);
      } else {
        formStatus.value = "error";
        const fieldsShown = [...applyQuestionServerErrors(result.errors), ...applyAuthorServerErrors(result.errors)];
        generalError.value = toFormFailure(result, [...TOPIC_FIELDS, ...fieldsShown]).banner;
      }
      return result;
    } catch {
      formStatus.value = "error";
      generalError.value = "An unexpected error occurred. Please try again.";
      return null;
    }
  };

  const remove = async () => {
    isDeleting.value = true;
    const result = await topicService.deleteTopic(topic.value.id);
    isDeleting.value = false;

    if (result.success) {
      // Unsaved edits of a deleted topic aren't worth a leave prompt
      markClean();
    }
    return result;
  };

  return {
    topic,
    formData,
    questions,
    isLoading,
    formStatus,
    isDeleting,
    generalError,
    newAuthorUsername,
    addAuthorError,
    authorErrors,
    authorListError,
    isEditMode,
    isTournamentTopic,
    isCoAuthoredTopic,
    isOthersTopic,
    readOnly,
    isContentLocked,
    contentReadOnly,
    contentDisabled,
    isBusy,
    isFormProcessing,
    showTournaments,
    lockingTournaments,
    ownerUsername,
    ownerIsListed,
    canAddAuthor,
    authorRows,
    addedUsernames,
    canAddQuestion,
    canRemoveQuestion,
    totalCost,
    totalCostError,
    questionCountError,
    isDirty,
    load,
    save,
    remove,
    applyPastedTopic,
    addQuestion,
    removeQuestion,
    onCellUpdate,
    onCellBlur,
    getFieldError,
    hasFieldError,
    validateAllQuestions,
    pickAuthor,
    addOwner,
    addAuthorByUsername,
    removeAuthor,
  };
}
