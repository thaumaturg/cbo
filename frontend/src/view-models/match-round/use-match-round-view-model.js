import { tournamentTopicsService } from "@/services/tournament-topics-service.js";
import { clientFailure } from "@/utils/error.js";
import { computed, ref, watch } from "vue";

/**
 * @typedef {Object} MatchRoundState - One round of the match as `MatchView` keeps it and this panel edits it
 * @property {number} numberInMatch - From 1
 * @property {string | null} selectedTopicId
 * @property {Object[]} questions - The topic's questions, as the saved round has them
 * @property {Record<string, boolean | null>} answers - By `"questionId::matchParticipantId"`; standard mode
 * @property {Record<string, number | null>} overrideCosts - By `"questionId::matchParticipantId"`; override mode
 * @property {boolean} isOverrideMode
 * @property {string | null} existingRoundId - Null until the round is saved
 * @property {boolean} hasChanges - Whether it changed since it was last saved or loaded
 */

/** @typedef {import("@/utils/error.js").ServiceResult} ServiceResult */

/**
 * The state, rules and actions of one round of a match (`MatchRoundPanel.vue`): choosing its topic, loading the
 * topic's details, switching the scoring mode and entering answers or override costs.
 *
 * It uses no component APIs. The round state belongs to the parent: every change goes out through `updateRoundState`
 * as the full next state, and comes back through `roundState`. The view reacts to what the actions return with
 * toasts, and loads nothing by itself; it calls `loadTopicDetails` on mount.
 *
 * @example
 * const vm = reactive(
 *   useMatchRoundViewModel({
 *     roundState: () => props.roundState,
 *     roundIndex: () => props.roundIndex,
 *     allRoundStates: () => props.allRoundStates,
 *     topics: () => props.topics,
 *     matchRounds: () => props.matchRounds,
 *     tournamentId: () => props.tournamentId,
 *     canEdit: () => props.canEdit,
 *     updateRoundState: (state) => emit("update:roundState", state),
 *   }),
 * );
 *
 * @param {Object} inputs - The panel's inputs, as getters so that the view model follows them
 * @param {() => MatchRoundState} inputs.roundState - The round, as the parent keeps it
 * @param {() => number} inputs.roundIndex - The round's index in `allRoundStates`
 * @param {() => MatchRoundState[]} inputs.allRoundStates - Every round of the match, saved or not
 * @param {() => Object[]} inputs.topics - Every topic of the tournament; empty unless the round can be edited
 * @param {() => Object[]} inputs.matchRounds - The match's saved rounds
 * @param {() => string} inputs.tournamentId - The match's tournament
 * @param {() => boolean} inputs.canEdit - Whether the current user may edit the round
 * @param {(state: MatchRoundState) => void} inputs.updateRoundState - Output callback, given the full next round state
 * @returns {{
 *   localQuestions: import("vue").Ref<Object[]>,
 *   localIsOverrideMode: import("vue").Ref<boolean>,
 *   topicDescription: import("vue").Ref<string>,
 *   isLoadingTopicDetails: import("vue").Ref<boolean>,
 *   takenTopicIds: import("vue").ComputedRef<string[]>,
 *   actualAuthors: import("vue").ComputedRef<Object[]>,
 *   hasEnteredAnswers: import("vue").ComputedRef<boolean>,
 *   selectedTopicOwnerUsername: import("vue").ComputedRef<string | undefined>,
 *   selectedTopicTitle: import("vue").ComputedRef<string | null>,
 *   loadTopicDetails: () => Promise<ServiceResult | undefined>,
 *   selectTopic: (topicId: string | null) => Promise<ServiceResult | undefined>,
 *   setOverrideMode: (value: boolean) => void,
 *   getAnswerValue: (questionId: string, participantId: string) => boolean | null,
 *   getOverrideCostValue: (questionId: string, participantId: string) => number | null,
 *   setAnswerValue: (questionId: string, participantId: string, value: boolean) => string | null,
 *   setOverrideCostValue: (questionId: string, participantId: string, value: number | null) => void,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `localQuestions`, `topicDescription` and the authors are the selected topic's details, as last loaded;
 *   `isLoadingTopicDetails` is set while they load, and from the start when the round already has a topic.
 *   `localIsOverrideMode` is the round's scoring mode.
 *
 *   Derived: `takenTopicIds` are the topics the match's other rounds have chosen, saved or not. `actualAuthors` are
 *   the topic's authors who really wrote it. `hasEnteredAnswers` is whether any answer or override cost is entered.
 *   `selectedTopicOwnerUsername` is the owner of the round's topic, from the tournament's topics or else the saved
 *   round. `selectedTopicTitle` is the saved round's topic title, or null.
 *
 *   Actions:
 *   - `loadTopicDetails` loads the details of the round's topic without updating the parent. It resolves to undefined
 *     when there's no topic, its details are already loaded or a newer fetch superseded this one, else to the service
 *     envelope, or to a `clientFailure` when the call threw.
 *   - `selectTopic` sets the round's topic and clears its answers, then loads the topic's details and sends its
 *     questions to the parent. It resolves to undefined when the topic was cleared or a newer choice superseded this
 *     one, else to the service envelope, or to a `clientFailure` when the call threw.
 *   - `setOverrideMode` sets the scoring mode and clears the answers.
 *   - `setAnswerValue` marks a participant's answer to a question right or wrong, or clears it when it already is. It
 *     returns the refusal message when another participant is already right on that question, else null.
 *   - `setOverrideCostValue` sets a participant's override cost for a question.
 */
export function useMatchRoundViewModel({
  roundState,
  roundIndex,
  allRoundStates,
  topics,
  matchRounds,
  tournamentId,
  canEdit,
  updateRoundState,
}) {
  const localQuestions = ref([]);
  const localAnswers = ref({});
  const localOverrideCosts = ref({});
  const localIsOverrideMode = ref(false);
  const topicAuthors = ref([]);
  const topicDescription = ref("");
  const topicDetailsLoadedForId = ref(null);
  // Start in loading state if there's already a topic selected (so everything loads together)
  const isLoadingTopicDetails = ref(!!roundState()?.selectedTopicId);

  watch(
    roundState,
    (newState) => {
      // Sync answers and mode from parent (these are managed by parent)
      localAnswers.value = { ...newState.answers };
      localOverrideCosts.value = { ...newState.overrideCosts };
      localIsOverrideMode.value = newState.isOverrideMode || false;

      if (!newState.selectedTopicId) {
        localQuestions.value = [];
        topicAuthors.value = [];
        topicDescription.value = "";
        topicDetailsLoadedForId.value = null;
      }
    },
    { immediate: true, deep: true },
  );

  // Topics the match's other rounds have chosen, saved or not, which this round can't pick
  const takenTopicIds = computed(() =>
    allRoundStates()
      .filter((_, idx) => idx !== roundIndex())
      .map((r) => r.selectedTopicId)
      .filter((id) => id !== null),
  );

  const getRoundByTopicId = (topicId) => {
    return matchRounds()?.find((r) => r.topicId === topicId) || null;
  };

  const getTopicById = (topicId) => {
    return topics().find((t) => t.topicId === topicId) || null;
  };

  const selectedTopicOwnerUsername = computed(() => {
    const topicId = roundState().selectedTopicId;
    return getTopicById(topicId)?.ownerUsername ?? getRoundByTopicId(topicId)?.topicOwnerUsername;
  });

  const selectedTopicTitle = computed(() => getRoundByTopicId(roundState().selectedTopicId)?.topicTitle ?? null);

  const actualAuthors = computed(() => {
    return topicAuthors.value.filter((a) => a.isAuthor);
  });

  const emitUpdate = (updates) => {
    updateRoundState({
      ...roundState(),
      ...updates,
    });
  };

  // Choosing topics quickly overlaps the fetches, and a slower earlier one mustn't overwrite the latest topic's details
  let latestFetch = 0;

  /**
   * Fetches topic details (questions, authors, description) from the API. A fetch that a newer one or clearing the
   * topic superseded changes nothing when it returns.
   * @param {string} topicId - The topic ID to fetch
   * @param {Object} options - Options for the fetch behavior
   * @param {boolean} options.emitChanges - Whether to send the questions to the parent through `updateRoundState`
   *   (for a new topic selection)
   * @returns {Promise<ServiceResult | undefined>} - The service envelope, or a `clientFailure` when the call threw, or
   *   undefined when it was superseded
   */
  const fetchTopicDetails = async (topicId, { emitChanges = false } = {}) => {
    const thisFetch = ++latestFetch;
    isLoadingTopicDetails.value = true;
    try {
      const result = await tournamentTopicsService.getTournamentTopic(tournamentId(), topicId);
      if (thisFetch !== latestFetch) return undefined;

      if (result.success) {
        localQuestions.value = result.data.questions || [];
        topicAuthors.value = result.data.authors || [];
        topicDescription.value = result.data.description || "";
        topicDetailsLoadedForId.value = topicId;

        if (emitChanges) {
          emitUpdate({ questions: result.data.questions || [] });
        }
      } else {
        localQuestions.value = [];
        topicAuthors.value = [];
        topicDescription.value = "";
        topicDetailsLoadedForId.value = null;

        if (emitChanges) {
          emitUpdate({ questions: [] });
        }
      }
      return result;
    } catch {
      if (thisFetch !== latestFetch) return undefined;

      localQuestions.value = [];
      topicAuthors.value = [];
      topicDescription.value = "";
      topicDetailsLoadedForId.value = null;

      if (emitChanges) {
        emitUpdate({ questions: [] });
      }
      return clientFailure("Could not load the questions. Please try again.");
    } finally {
      if (thisFetch === latestFetch) isLoadingTopicDetails.value = false;
    }
  };

  const loadTopicDetails = async () => {
    const topicId = roundState().selectedTopicId;
    if (!topicId || topicId === topicDetailsLoadedForId.value) return;

    return fetchTopicDetails(topicId);
  };

  const getAnswerValue = (questionId, participantId) => {
    const key = `${questionId}::${participantId}`;
    return localAnswers.value[key] ?? null;
  };

  const getOverrideCostValue = (questionId, participantId) => {
    const key = `${questionId}::${participantId}`;
    return localOverrideCosts.value[key] ?? null;
  };

  const setAnswerValue = (questionId, participantId, value) => {
    if (!canEdit()) return null;

    const key = `${questionId}::${participantId}`;
    const currentValue = localAnswers.value[key];

    if (currentValue === value) {
      localAnswers.value[key] = null;
      emitUpdate({ hasChanges: true, answers: { ...localAnswers.value } });
      return null;
    }

    if (value === true) {
      const existingCorrectKey = Object.entries(localAnswers.value).find(
        ([k, v]) => k.startsWith(`${questionId}::`) && k !== key && v === true,
      );

      if (existingCorrectKey) {
        return "Each question can have only one correct answer.";
      }
    }

    localAnswers.value[key] = value;
    emitUpdate({ hasChanges: true, answers: { ...localAnswers.value } });
    return null;
  };

  const setOverrideCostValue = (questionId, participantId, value) => {
    if (!canEdit()) return;

    const key = `${questionId}::${participantId}`;
    localOverrideCosts.value[key] = value;
    emitUpdate({ hasChanges: true, overrideCosts: { ...localOverrideCosts.value } });
  };

  const hasEnteredAnswers = computed(
    () =>
      Object.values(localAnswers.value).some((value) => value != null) ||
      Object.values(localOverrideCosts.value).some((value) => value != null),
  );

  const setOverrideMode = (value) => {
    localIsOverrideMode.value = value;
    localAnswers.value = {};
    localOverrideCosts.value = {};
    emitUpdate({
      isOverrideMode: value,
      answers: {},
      overrideCosts: {},
      hasChanges: true,
    });
  };

  const selectTopic = async (topicId) => {
    // One update when clearing: a second one in the same tick would spread the stale round state and restore the topic
    emitUpdate({
      selectedTopicId: topicId,
      answers: {},
      overrideCosts: {},
      hasChanges: true,
      ...(topicId ? {} : { questions: [] }),
    });

    localAnswers.value = {};
    localOverrideCosts.value = {};

    if (topicId) {
      return fetchTopicDetails(topicId, { emitChanges: true });
    }

    // A fetch for the topic that was cleared mustn't bring its details back
    latestFetch++;
    isLoadingTopicDetails.value = false;
  };

  return {
    localQuestions,
    localIsOverrideMode,
    topicDescription,
    isLoadingTopicDetails,
    takenTopicIds,
    actualAuthors,
    hasEnteredAnswers,
    selectedTopicOwnerUsername,
    selectedTopicTitle,
    loadTopicDetails,
    selectTopic,
    setOverrideMode,
    getAnswerValue,
    getOverrideCostValue,
    setAnswerValue,
    setOverrideCostValue,
  };
}
