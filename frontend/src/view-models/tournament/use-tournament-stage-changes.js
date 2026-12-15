import { tournamentService } from "@/services/tournament-service.js";
import { clientFailure } from "@/utils/error.js";
import { ref } from "vue";

const UNEXPECTED_ERROR = "An unexpected error occurred. Please try again.";

/**
 * The tournament's stage changes for `useTournamentViewModel`: Start Qualifications, Start Playoff and End
 * Tournament, each with its busy flag set until the follow-up reloads finish.
 * @param {Object} inputs
 * @param {() => Object} inputs.tournament - The loaded tournament
 * @param {(tournament: Object) => void} inputs.applyTournament - Replaces the tournament
 * @param {() => Promise<import("@/utils/error.js").ServiceResult>} inputs.refresh - Reloads the tournament
 * @param {() => Promise<import("@/utils/error.js").ServiceResult | undefined>} inputs.loadStageData - Reloads the
 *   matches and Players
 * @param {() => Promise<import("@/utils/error.js").ServiceResult | undefined>} inputs.loadMatches - Reloads the matches
 */
export function useTournamentStageChanges({ tournament, applyTournament, refresh, loadStageData, loadMatches }) {
  const isStartingQualifications = ref(false);
  const isStartingPlayoff = ref(false);
  const isEndingTournament = ref(false);

  const startQualifications = async () => {
    isStartingQualifications.value = true;
    try {
      const result = await tournamentService.startQualifications(tournament().id);
      if (!result.success) return { result };

      const refreshResult = await refresh();
      const matchesResult = await loadStageData();
      return { result, refreshResult, matchesResult };
    } catch (error) {
      console.error("Error starting Qualifications:", error);
      return { result: clientFailure(UNEXPECTED_ERROR) };
    } finally {
      isStartingQualifications.value = false;
    }
  };

  const startPlayoff = async () => {
    isStartingPlayoff.value = true;
    try {
      const result = await tournamentService.startPlayoff(tournament().id);
      if (!result.success) return { result };

      applyTournament(result.data);
      const matchesResult = await loadStageData();
      return { result, matchesResult };
    } catch (error) {
      console.error("Error starting the Playoff:", error);
      return { result: clientFailure(UNEXPECTED_ERROR) };
    } finally {
      isStartingPlayoff.value = false;
    }
  };

  const endTournament = async () => {
    isEndingTournament.value = true;
    try {
      const result = await tournamentService.endTournament(tournament().id);
      if (!result.success) return { result };

      applyTournament(result.data);
      // Every match locks once the tournament has ended
      const matchesResult = await loadMatches();
      return { result, matchesResult };
    } catch (error) {
      console.error("Error ending the tournament:", error);
      return { result: clientFailure(UNEXPECTED_ERROR) };
    } finally {
      isEndingTournament.value = false;
    }
  };

  return {
    isStartingQualifications,
    isStartingPlayoff,
    isEndingTournament,
    startQualifications,
    startPlayoff,
    endTournament,
  };
}
