import { tournamentService } from "@/services/tournament-service.js";
import { clientFailure } from "@/utils/error.js";
import { hasPlayoffStarted, isPreparationsStage } from "@/utils/tournament.js";
import { useTournamentStageChanges } from "@/view-models/tournament/use-tournament-stage-changes.js";
import { useTournamentStageData } from "@/view-models/tournament/use-tournament-stage-data.js";
import { computed, ref, watch } from "vue";

/** @typedef {import("@/utils/error.js").ServiceResult} ServiceResult */

/**
 * The state, rules and actions of the tournament screen (`TournamentView.vue`): loading a tournament with its
 * matches and Players, who may manage it at its stage, the stage tab, and Start Qualifications, Start Playoff and End
 * Tournament. Built from `useTournamentStageData` and `useTournamentStageChanges`.
 *
 * It uses no component APIs, so the view reacts to what the actions return with toasts and dialogs. It loads nothing
 * by itself; the view calls `load` once it's mounted. The role comes from the loaded tournament.
 *
 * @example
 * const vm = reactive(useTournamentViewModel({ tournamentId: () => route.params.tournamentId }));
 *
 * @param {Object} inputs - The screen's inputs, as getters so that the view model follows them
 * @param {() => string} inputs.tournamentId - The route's tournament, which every load uses
 * @returns {{
 *   tournament: import("vue").Ref<Object | null>,
 *   matches: import("vue").Ref<Object[]>,
 *   participants: import("vue").Ref<Object[]>,
 *   isLoadingTournament: import("vue").Ref<boolean>,
 *   loadError: import("vue").Ref<string | null>,
 *   isStartingQualifications: import("vue").Ref<boolean>,
 *   isStartingPlayoff: import("vue").Ref<boolean>,
 *   isEndingTournament: import("vue").Ref<boolean>,
 *   stageTab: import("vue").Ref<"qualifications" | "playoff">,
 *   stage: import("vue").ComputedRef<string | undefined>,
 *   isInPreparations: import("vue").ComputedRef<boolean>,
 *   isInQualifications: import("vue").ComputedRef<boolean>,
 *   isInPlayoff: import("vue").ComputedRef<boolean>,
 *   isPlayoffStarted: import("vue").ComputedRef<boolean>,
 *   isCreator: import("vue").ComputedRef<boolean>,
 *   canManage: import("vue").ComputedRef<boolean>,
 *   canManageStaffOnly: import("vue").ComputedRef<boolean>,
 *   participantsReadOnly: import("vue").ComputedRef<boolean>,
 *   settingsReadOnly: import("vue").ComputedRef<boolean>,
 *   isLoadingStageData: import("vue").ComputedRef<boolean>,
 *   qualificationMatches: import("vue").ComputedRef<Object[]>,
 *   canStartPlayoff: import("vue").ComputedRef<boolean>,
 *   canEndTournament: import("vue").ComputedRef<boolean>,
 *   load: () => Promise<{ result: ServiceResult, matchesResult?: ServiceResult }>,
 *   startQualifications: () => Promise<{ result: ServiceResult, refreshResult?: ServiceResult,
 *     matchesResult?: ServiceResult }>,
 *   startPlayoff: () => Promise<{ result: ServiceResult, matchesResult?: ServiceResult }>,
 *   endTournament: () => Promise<{ result: ServiceResult, matchesResult?: ServiceResult }>,
 *   applyTournament: (tournament: Object) => void,
 *   applyRolledBack: (tournament: Object) => Promise<{ matchesResult?: ServiceResult }>,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `tournament` is the tournament as last loaded, saved or changed; a failed load keeps the previous one.
 *   `matches` are all its matches, and `participants` its Players only, for Standings; both are empty in
 *   Preparations. `isLoadingTournament` starts true and covers only the tournament's request. `loadError` is the
 *   error page's message. The three busy flags are set while their action runs, including its follow-up reloads.
 *   `stageTab` is the selected stage tab; it moves to `"playoff"` whenever the stage changes to one where the Playoff
 *   has started, else to `"qualifications"`.
 *
 *   Derived: `stage` is the tournament's current stage. `canManage` is whether the user, the Creator, may change the
 *   tournament: only in Preparations. `canManageStaffOnly` is whether the Creator may still manage Organizers and
 *   Guests: once started and until it has ended. `participantsReadOnly` and `settingsReadOnly` follow from them.
 *   `isLoadingStageData` is set while the matches or Players load. `qualificationMatches` are the qualification
 *   matches among `matches`. `canStartPlayoff` is whether every qualification match is finished, with at least one
 *   and nothing loading. `canEndTournament` is whether the tournament is in the Playoff and its Final is decided.
 *
 *   Actions (a result key is absent when its step didn't run; `matchesResult` is undefined when the step ran in
 *   Preparations and so only cleared the lists):
 *   - `load` loads the route's tournament, and then its matches and Players unless it's in Preparations. It
 *     resolves to `{ result, matchesResult }` on success, or to `{ result }` in Preparations. On failure it sets
 *     `loadError` and resolves to `{ result }`, with a `clientFailure` as `result` when it threw.
 *   - `startQualifications` starts Qualifications. On success it doesn't use the returned tournament: it reloads it,
 *     then the matches and Players, and resolves to `{ result, refreshResult, matchesResult }`.
 *   - `startPlayoff` starts the Playoff. On success it applies the returned tournament, reloads the matches and
 *     Players, and resolves to `{ result, matchesResult }`.
 *   - `endTournament` ends the tournament. On success it applies the returned tournament, reloads the matches only,
 *     and resolves to `{ result, matchesResult }`.
 *   - Each of the three resolves to `{ result }` on failure, with a `clientFailure` as `result` when it threw.
 *   - `applyTournament` replaces the tournament, for example after the settings were saved.
 *   - `applyRolledBack` replaces the tournament after a roll back, reloads the matches and Players, and resolves to
 *     `{ matchesResult }`.
 */
export function useTournamentViewModel({ tournamentId }) {
  const tournament = ref(null);
  const isLoadingTournament = ref(true);
  const loadError = ref(null);
  const stageTab = ref("qualifications");

  const stage = computed(() => tournament.value?.currentStage);
  const isInPreparations = computed(() => isPreparationsStage(stage.value));
  const isInQualifications = computed(() => stage.value === "Qualifications");
  const isInPlayoff = computed(() => stage.value === "Playoff");
  const isPlayoffStarted = computed(() => hasPlayoffStarted(stage.value));
  const isCreator = computed(() => tournament.value?.currentUserRole === "Creator");
  // Only the Creator can change the tournament, and only before Start Qualifications
  const canManage = computed(() => isCreator.value && isInPreparations.value);

  // Once started and until it has ended, the Creator can still add, remove and switch Organizers and Guests
  const canManageStaffOnly = computed(() => isCreator.value && !isInPreparations.value && stage.value !== "Ended");

  const participantsReadOnly = computed(() => !canManage.value && !canManageStaffOnly.value);
  const settingsReadOnly = computed(() => !canManage.value);

  // The top tab follows the stage: Playoff once it has started, Qualifications before
  watch(stage, () => {
    stageTab.value = isPlayoffStarted.value ? "playoff" : "qualifications";
  });

  const {
    matches,
    participants,
    isLoadingStageData,
    qualificationMatches,
    canStartPlayoff,
    canEndTournament,
    loadMatches,
    loadStageData,
  } = useTournamentStageData({
    tournamentId,
    isInPreparations: () => isInPreparations.value,
    isInPlayoff: () => isInPlayoff.value,
  });

  const applyTournament = (updatedTournament) => {
    tournament.value = updatedTournament;
  };

  // A roll back wipes matches and totals, so they are loaded again for the stage it went back to
  const applyRolledBack = async (rolledBackTournament) => {
    tournament.value = rolledBackTournament;
    const matchesResult = await loadStageData();
    return { matchesResult };
  };

  const load = async () => {
    isLoadingTournament.value = true;
    loadError.value = null;

    let result;
    try {
      result = await tournamentService.getTournamentById(tournamentId());
      if (result.success) {
        tournament.value = result.data;
      } else {
        loadError.value = result.message;
      }
    } catch (error) {
      console.error("Error fetching tournament:", error);
      loadError.value = "Failed to load tournament. Please try again.";
      return { result: clientFailure("Could not load the tournament. Please try again.") };
    } finally {
      isLoadingTournament.value = false;
    }

    if (!result.success || isInPreparations.value) return { result };

    const matchesResult = await loadStageData();
    return { result, matchesResult };
  };

  // Reloads the tournament while the page stays on screen, unlike load's loading state
  const refresh = async () => {
    const result = await tournamentService.getTournamentById(tournamentId());
    if (result.success) {
      tournament.value = result.data;
    }
    return result;
  };

  const {
    isStartingQualifications,
    isStartingPlayoff,
    isEndingTournament,
    startQualifications,
    startPlayoff,
    endTournament,
  } = useTournamentStageChanges({
    tournament: () => tournament.value,
    applyTournament,
    refresh,
    loadStageData,
    loadMatches,
  });

  return {
    tournament,
    matches,
    participants,
    isLoadingTournament,
    loadError,
    isStartingQualifications,
    isStartingPlayoff,
    isEndingTournament,
    stageTab,
    stage,
    isInPreparations,
    isInQualifications,
    isInPlayoff,
    isPlayoffStarted,
    isCreator,
    canManage,
    canManageStaffOnly,
    participantsReadOnly,
    settingsReadOnly,
    isLoadingStageData,
    qualificationMatches,
    canStartPlayoff,
    canEndTournament,
    load,
    startQualifications,
    startPlayoff,
    endTournament,
    applyTournament,
    applyRolledBack,
  };
}
