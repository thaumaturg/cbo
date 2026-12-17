import { LIMITS } from "@/domain/limits.js";
import { tournamentMatchesService } from "@/services/tournament-matches-service.js";
import { tournamentRoundsService } from "@/services/tournament-rounds-service.js";
import { tournamentService } from "@/services/tournament-service.js";
import { confirmationFollowUp, isMatchFinished } from "@/utils/match.js";
import { defaultTopicPickerSettings } from "@/utils/match-topics.js";
import { useMatchRounds } from "@/view-models/match/use-match-rounds.js";
import { computed, ref } from "vue";

/** @typedef {import("@/utils/error.js").ServiceResult} ServiceResult */
/** @typedef {import("@/view-models/match/use-match-rounds.js").MatchRoundState} MatchRoundState */

/**
 * @typedef {Object} RefreshedResult - What an action that refreshes the match resolves to
 * @property {ServiceResult} result - The action's request
 * @property {ServiceResult} [matchResult] - The refresh after a successful request: its failed match or match list
 *   call, else the match's envelope. Absent when the request failed or another match started loading meanwhile.
 */

/**
 * The state, rules and actions of the match screen (`MatchView.vue`): loading a match with its tournament role, its
 * rounds and the topics they can play, saving and deleting rounds, and confirming and reopening the match. Built
 * from `useMatchRounds`.
 *
 * It uses no component APIs, so the view reacts to what the actions return with toasts and dialogs. It loads nothing
 * by itself; the view calls `load` whenever the route's match changes.
 *
 * @example
 * const vm = reactive(
 *   useMatchViewModel({
 *     tournamentId: () => route.params.tournamentId,
 *     matchId: () => route.params.matchId,
 *   }),
 * );
 *
 * @param {Object} inputs - The screen's inputs, as getters so that the view model follows them
 * @param {() => string} inputs.tournamentId - The match's tournament
 * @param {() => string | undefined} inputs.matchId - The match; undefined for a moment while leaving the page
 * @returns {{
 *   match: import("vue").Ref<Object | null>,
 *   topics: import("vue").Ref<Object[]>,
 *   topicsLoadFailed: import("vue").Ref<boolean>,
 *   topicPickerSettings: import("vue").Ref<Record<number, Object>>,
 *   isLoading: import("vue").Ref<boolean>,
 *   loadError: import("vue").Ref<string | null>,
 *   isProcessing: import("vue").Ref<boolean>,
 *   reopenDeletions: import("vue").Ref<Object[]>,
 *   roundStates: import("vue").Ref<MatchRoundState[]>,
 *   expandedPanels: import("vue").Ref<string[]>,
 *   canEdit: import("vue").ComputedRef<boolean>,
 *   settledMatch: import("vue").ComputedRef<Object | undefined>,
 *   participants: import("vue").ComputedRef<Object[]>,
 *   roundsPerMatch: import("vue").ComputedRef<number>,
 *   nextRoundNumber: import("vue").ComputedRef<number | null>,
 *   isFinished: import("vue").ComputedRef<boolean>,
 *   hasUnsavedRounds: import("vue").ComputedRef<boolean>,
 *   showConfirm: import("vue").ComputedRef<boolean>,
 *   isReadyToConfirm: import("vue").ComputedRef<boolean>,
 *   showReopen: import("vue").ComputedRef<boolean>,
 *   followUp: import("vue").ComputedRef<Object | null>,
 *   load: () => Promise<{ result: ServiceResult, matchResult?: ServiceResult } | null>,
 *   waitsForEarlierRound: (roundState: MatchRoundState) => boolean,
 *   updateRoundState: (index: number, state: MatchRoundState) => void,
 *   canDeleteRound: (index: number) => boolean,
 *   saveRound: (index: number) => Promise<RefreshedResult | { result: ServiceResult, check: "topic" | "answers" }
 *     | null>,
 *   deleteRound: (roundState: MatchRoundState) => Promise<RefreshedResult>,
 *   confirmMatch: () => Promise<RefreshedResult>,
 *   loadReopenDeletions: () => Promise<ServiceResult>,
 *   reopenMatch: () => Promise<RefreshedResult>,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `match` is the match with its rounds as last loaded; a failed load keeps the previous one. `topics` are
 *   the topics the match's rounds can play, and empty unless the match can be edited or when they failed to load, as
 *   `topicsLoadFailed` then says. `topicPickerSettings` holds
 *   each round's topic picker settings by number in the match, for every round the match can play. `loadError` is
 *   the error page's message. `isProcessing` is set while any request runs, including the refresh after it.
 *   `reopenDeletions` lists the matches reopening deletes, as last checked. `roundStates` are the rounds the panels
 *   edit: every round of an editable match, else only the played ones. `expandedPanels` are the open panels, by
 *   round number as a string.
 *
 *   Derived: `canEdit` is whether the current user, the Creator, may edit the rounds of an unlocked match.
 *   `settledMatch` is the playoff match or Final a shootout settles. `nextRoundNumber` is the first unplayed round,
 *   the only one that can be started. `isFinished` is whether every round was saved. `showConfirm` and `showReopen`
 *   are whether to offer Confirm and Reopen; `isReadyToConfirm` is whether Confirm can be used. `followUp` is the
 *   shootout or decided match a confirmed match led to.
 *
 *   Actions:
 *   - `load` loads the route's match. It resolves to null when a newer load started meanwhile, having changed
 *     nothing. `result` is the tournament's envelope. A failure sets `loadError` and resolves to `{ result }` when the
 *     tournament failed, else to `{ result, matchResult }` with the failed match or match list call. On success it
 *     resolves to `{ result, matchResult }`, after loading the topics and resetting the rounds, the picker settings
 *     and the open panels.
 *   - `saveRound` creates or updates a round. It resolves to null without a request when the match can't be edited,
 *     and to `{ result: clientFailure, check }` when the round has no topic (`"topic"`) or its answers aren't valid
 *     (`"answers"`).
 *   - `saveRound`, `deleteRound`, `confirmMatch` and `reopenMatch` otherwise resolve to `{ result, matchResult }`
 *     (see `RefreshedResult`), after refreshing the match on success. A refresh keeps the picker settings, the open
 *     panels and the unsaved changes of every round but the one saved or deleted; that round keeps changes made while
 *     the request ran. A kept round may now wait for an earlier one, after deleting that one. When another match
 *     started loading meanwhile, the refresh changes nothing.
 *   - `canDeleteRound` is whether a round can be deleted: a saved round of an editable match.
 *   - `loadReopenDeletions` checks what reopening deletes and resolves to the service envelope. A failure keeps the
 *     previous `reopenDeletions`.
 */
export function useMatchViewModel({ tournamentId, matchId }) {
  const match = ref(null);
  const matches = ref([]);
  const currentUserRole = ref(null);
  const topics = ref([]);
  const topicsLoadFailed = ref(false);
  // Each round's topic picker settings, by number in the match. Saving or deleting rounds keeps them; loading a match,
  // on reload or another match, resets them.
  const topicPickerSettings = ref({});
  const isLoading = ref(true);
  const loadError = ref(null);
  const isProcessing = ref(false);
  const reopenDeletions = ref([]);
  const expandedPanels = ref([]);

  const isCreator = computed(() => currentUserRole.value === "Creator");
  const canEdit = computed(() => isCreator.value && match.value?.isLocked === false);

  // The playoff match or Final a shootout settles, for its title and links
  const settledMatch = computed(() => matches.value.find((other) => other.id === match.value?.settledMatchId));

  const participants = computed(() => match.value?.matchParticipants || []);

  const roundsPerMatch = computed(() => LIMITS.matches.roundsPerMatch[match.value?.type] ?? 0);

  const {
    roundStates,
    nextRoundNumber,
    hasUnsavedRounds,
    initializeRoundStates,
    refreshRoundStates,
    updateRoundState,
    waitsForEarlierRound,
    canDeleteRound,
    buildRoundRequest,
  } = useMatchRounds({
    match: () => match.value,
    canEdit: () => canEdit.value,
    roundsPerMatch: () => roundsPerMatch.value,
  });

  const isFinished = computed(
    () => match.value != null && isMatchFinished({ type: match.value.type, roundsCount: match.value.rounds.length }),
  );

  const showConfirm = computed(() => isCreator.value && !!match.value?.canConfirm);
  const isReadyToConfirm = computed(() => isFinished.value && !hasUnsavedRounds.value);

  const showReopen = computed(() => isCreator.value && !!match.value?.canReopen);

  const followUp = computed(() => (match.value ? confirmationFollowUp(match.value, matches.value) : null));

  // Following a link to another match reloads this page; a slower earlier load mustn't overwrite the newer one
  let latestLoad = 0;

  // Only a match that can be edited offers topics; reopening a match makes it editable again. `isCurrent` says whether
  // the response is still for the loaded match.
  const loadTopics = async (isCurrent) => {
    if (!canEdit.value) {
      topics.value = [];
      topicsLoadFailed.value = false;
      return;
    }

    const topicsResult = await tournamentMatchesService.getMatchTopics(tournamentId(), matchId());
    if (!isCurrent()) return;

    // A failure empties the list, so it can't offer another match's topics
    topics.value = topicsResult.success ? topicsResult.data : [];
    topicsLoadFailed.value = !topicsResult.success;
  };

  // Every round the match can play gets settings, so a match reopened later has them too
  const initializeTopicPickerSettings = () => {
    topicPickerSettings.value = Object.fromEntries(
      Array.from({ length: roundsPerMatch.value }, (_, index) => [index + 1, defaultTopicPickerSettings()]),
    );
  };

  const load = async () => {
    const thisLoad = ++latestLoad;
    const isCurrent = () => thisLoad === latestLoad;
    isLoading.value = true;
    loadError.value = null;

    try {
      const [tournamentResult, matchResult, matchesResult] = await Promise.all([
        tournamentService.getTournamentById(tournamentId()),
        tournamentMatchesService.getMatchWithRounds(tournamentId(), matchId()),
        tournamentMatchesService.getMatches(tournamentId()),
      ]);
      if (!isCurrent()) return null;

      if (!tournamentResult.success) {
        loadError.value = tournamentResult.message;
        return { result: tournamentResult };
      }
      currentUserRole.value = tournamentResult.data.currentUserRole;

      const failedMatchResult = [matchResult, matchesResult].find((result) => !result.success);
      if (failedMatchResult) {
        loadError.value = failedMatchResult.message;
        return { result: tournamentResult, matchResult: failedMatchResult };
      }
      match.value = matchResult.data;
      matches.value = matchesResult.data;

      await loadTopics(isCurrent);
      if (!isCurrent()) return null;

      // In one step with `isLoading` (see `finally`), so the panels mount open and with their picker settings
      initializeRoundStates();
      initializeTopicPickerSettings();
      expandedPanels.value = roundStates.value.map((r) => String(r.numberInMatch));
      return { result: tournamentResult, matchResult };
    } finally {
      if (isCurrent()) isLoading.value = false;
    }
  };

  // Reloads the match after a change, keeping the picker settings, open panels and unsaved changes except those
  // `sentState` sent; resolves to the failed call, else the match's envelope. It changes nothing and resolves to null
  // once another match started loading, as `isCurrent` then says.
  const refresh = async (isCurrent, sentState) => {
    const [matchResult, matchesResult] = await Promise.all([
      tournamentMatchesService.getMatchWithRounds(tournamentId(), matchId()),
      tournamentMatchesService.getMatches(tournamentId()),
    ]);
    if (!isCurrent()) return null;

    if (matchResult.success) {
      match.value = matchResult.data;
    }
    if (matchesResult.success) {
      matches.value = matchesResult.data;
    }

    await loadTopics(isCurrent);
    if (!isCurrent()) return null;

    refreshRoundStates(sentState);

    return [matchResult, matchesResult].find((result) => !result.success) ?? matchResult;
  };

  // Sends an action's request with the buttons disabled, and refreshes the match after it succeeds. `sentState` is
  // the round state the request sent, if any.
  const sendAndRefresh = async (send, sentState = null) => {
    const loadAtStart = latestLoad;
    isProcessing.value = true;
    try {
      const result = await send();
      if (!result.success) return { result };

      const matchResult = await refresh(() => loadAtStart === latestLoad, sentState);
      return matchResult ? { result, matchResult } : { result };
    } finally {
      isProcessing.value = false;
    }
  };

  const saveRound = async (index) => {
    if (!canEdit.value) return null;

    const roundState = roundStates.value[index];
    const { refusal, roundData } = buildRoundRequest(roundState);
    if (refusal) return refusal;

    return sendAndRefresh(
      () =>
        roundState.existingRoundId
          ? tournamentRoundsService.updateRound(tournamentId(), matchId(), roundState.numberInMatch, roundData)
          : tournamentRoundsService.createRound(tournamentId(), matchId(), roundData),
      roundState,
    );
  };

  const deleteRound = (roundState) =>
    sendAndRefresh(
      () => tournamentRoundsService.deleteRound(tournamentId(), matchId(), roundState.numberInMatch),
      roundState,
    );

  const confirmMatch = () => sendAndRefresh(() => tournamentMatchesService.confirmMatch(tournamentId(), matchId()));

  const loadReopenDeletions = async () => {
    isProcessing.value = true;
    try {
      const deletionsResult = await tournamentMatchesService.getReopenDeletions(tournamentId(), matchId());
      if (deletionsResult.success) {
        reopenDeletions.value = deletionsResult.data;
      }
      return deletionsResult;
    } finally {
      isProcessing.value = false;
    }
  };

  const reopenMatch = () => sendAndRefresh(() => tournamentMatchesService.reopenMatch(tournamentId(), matchId()));

  return {
    match,
    topics,
    topicsLoadFailed,
    topicPickerSettings,
    isLoading,
    loadError,
    isProcessing,
    reopenDeletions,
    roundStates,
    expandedPanels,
    canEdit,
    settledMatch,
    participants,
    roundsPerMatch,
    nextRoundNumber,
    isFinished,
    hasUnsavedRounds,
    showConfirm,
    isReadyToConfirm,
    showReopen,
    followUp,
    load,
    waitsForEarlierRound,
    updateRoundState,
    canDeleteRound,
    saveRound,
    deleteRound,
    confirmMatch,
    loadReopenDeletions,
    reopenMatch,
  };
}
