import { tournamentMatchesService } from "@/services/tournament-matches-service.js";
import { tournamentParticipantsService } from "@/services/tournament-participants-service.js";
import { clientFailure } from "@/utils/error.js";
import { isFinalDecided, isMatchFinished, isQualificationMatch } from "@/utils/match.js";
import { computed, ref } from "vue";

/**
 * The tournament's stage data for `useTournamentViewModel`: its matches, its Players for Standings, loading them, and
 * the Start Playoff and End Tournament gates that read them. Nothing loads in Preparations; the lists are cleared.
 * @param {Object} inputs
 * @param {() => string} inputs.tournamentId - The route's tournament
 * @param {() => boolean} inputs.isInPreparations - Whether the tournament is in Preparations
 * @param {() => boolean} inputs.isInPlayoff - Whether the tournament is in the Playoff
 */
export function useTournamentStageData({ tournamentId, isInPreparations, isInPlayoff }) {
  const matches = ref([]);
  const participants = ref([]);
  const isLoadingMatches = ref(false);
  const isLoadingParticipants = ref(false);

  const isLoadingStageData = computed(() => isLoadingMatches.value || isLoadingParticipants.value);
  const qualificationMatches = computed(() => matches.value.filter(isQualificationMatch));

  const canStartPlayoff = computed(
    () =>
      !isLoadingStageData.value &&
      qualificationMatches.value.length > 0 &&
      qualificationMatches.value.every(isMatchFinished),
  );
  const canEndTournament = computed(() => isInPlayoff() && isFinalDecided(matches.value));

  // Resolves to undefined in Preparations, else to the envelope, or to a `clientFailure` when it threw
  const loadMatches = async () => {
    if (isInPreparations()) {
      matches.value = [];
      return undefined;
    }

    isLoadingMatches.value = true;

    try {
      const result = await tournamentMatchesService.getMatches(tournamentId());
      if (result.success) {
        matches.value = result.data;
      } else {
        console.error("Failed to fetch matches:", result.message);
      }
      return result;
    } catch (error) {
      console.error("Error fetching matches:", error);
      return clientFailure("Could not load the matches. Please try again.");
    } finally {
      isLoadingMatches.value = false;
    }
  };

  // Players only, for Standings. A failure only logs: Standings just don't show
  const loadParticipants = async () => {
    if (isInPreparations()) {
      participants.value = [];
      return;
    }

    isLoadingParticipants.value = true;

    try {
      const result = await tournamentParticipantsService.getAllParticipants(tournamentId(), "Player");
      if (result.success) {
        participants.value = result.data;
      } else {
        console.error("Failed to fetch participants:", result.message);
      }
    } catch (error) {
      console.error("Error fetching participants:", error);
    } finally {
      isLoadingParticipants.value = false;
    }
  };

  // Resolves to what `loadMatches` resolved to
  const loadStageData = async () => {
    const [matchesResult] = await Promise.all([loadMatches(), loadParticipants()]);
    return matchesResult;
  };

  return {
    matches,
    participants,
    isLoadingMatches,
    isLoadingParticipants,
    isLoadingStageData,
    qualificationMatches,
    canStartPlayoff,
    canEndTournament,
    loadMatches,
    loadParticipants,
    loadStageData,
  };
}
