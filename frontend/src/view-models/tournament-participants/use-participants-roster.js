import { LIMITS } from "@/domain/limits.js";
import { computed } from "vue";

const roleOrder = {
  Creator: 0,
  Organizer: 1,
  Guest: 2,
};

/**
 * The participants as `useTournamentParticipantsViewModel` lists and counts them: staff and Players in table order,
 * the counts and topic totals of the heading, and the usernames the friend picker leaves out.
 * @param {Object} inputs
 * @param {import("vue").Ref<Object[]>} inputs.participants - Every participant, of all roles
 * @param {() => Object} inputs.tournament - The tournament, for its size
 */
export function useParticipantsRoster({ participants, tournament }) {
  const staff = computed(() => {
    return participants.value
      .filter((p) => p.role !== "Player")
      .sort((a, b) => {
        const roleComparison = roleOrder[a.role] - roleOrder[b.role];
        if (roleComparison !== 0) return roleComparison;
        return a.username.localeCompare(b.username);
      });
  });

  const players = computed(() => {
    return participants.value
      .filter((p) => p.role === "Player")
      .sort((a, b) => {
        if (a.seed !== b.seed) return a.seed - b.seed;
        return a.username.localeCompare(b.username);
      });
  });

  const organizerCount = computed(() => participants.value.filter((p) => p.role === "Organizer").length);
  const guestCount = computed(() => participants.value.filter((p) => p.role === "Guest").length);
  const participantsMax = computed(() => tournament().tournamentSize * LIMITS.tournaments.participantsPerSizeMax);

  const totalTopicsCount = computed(() => participants.value.reduce((sum, p) => sum + p.topicsCount, 0));
  const totalPlayedTopicsCount = computed(() => participants.value.reduce((sum, p) => sum + p.playedTopicsCount, 0));

  // Participants, whom the friend picker doesn't suggest
  const participantUsernames = computed(() => participants.value.map((p) => p.username));

  return {
    staff,
    players,
    organizerCount,
    guestCount,
    participantsMax,
    totalTopicsCount,
    totalPlayedTopicsCount,
    participantUsernames,
  };
}
