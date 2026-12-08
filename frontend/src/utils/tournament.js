import { LIMITS } from "@/domain/limits.js";
import { sameUsername } from "@/utils/username.js";

/**
 * Whether a tournament is still in Preparations. The API only accepts changes to
 * the settings, participants and seeding during this stage, except that Organizers
 * and Guests can be added and removed until it has ended.
 * @param {string|null|undefined} stage - Tournament stage name
 * @returns {boolean}
 */
export const isPreparationsStage = (stage) => stage === "Preparations";

/**
 * Whether a tournament's Playoff has started: it is in the Playoff or has ended.
 * @param {string|null|undefined} stage - Tournament stage name
 * @returns {boolean}
 */
export const hasPlayoffStarted = (stage) => stage === "Playoff" || stage === "Ended";

/**
 * Whether participants' tournament topics can be Locked at a stage, and so whether Lock topics and Unlock topics
 * apply: during Qualifications and the Playoff.
 * @param {string|null|undefined} stage - Tournament stage name
 * @returns {boolean}
 */
export const topicLocksApplyIn = (stage) => stage === "Qualifications" || stage === "Playoff";

/**
 * How the current participant can change their tournament topics:
 * - `full`: add, remove, reorder and leave empty slots, in Preparations or while unlocked;
 * - `append-only`: only add topics after the last one, while Locked;
 * - `read-only`: nothing, once the tournament has ended.
 * Topics played in the tournament stay at their positions in every mode.
 * @param {string|null|undefined} stage - Tournament stage name
 * @param {boolean} areTopicsLocked - Whether the participant is Locked
 * @returns {"full"|"append-only"|"read-only"}
 */
export const topicsEditMode = (stage, areTopicsLocked) => {
  if (stage === "Ended") return "read-only";
  return topicLocksApplyIn(stage) && areTopicsLocked ? "append-only" : "full";
};

/** The tournament stages in the order a tournament moves through them. */
export const TOURNAMENT_STAGES = ["Preparations", "Qualifications", "Playoff", "Ended"];

const ROLL_BACK_WIPES = {
  Preparations:
    "Every match, round and answer, all totals, and the start and end times will be deleted. Participants, seeding, topics and settings can be edited again.",
  Qualifications:
    "Every playoff match, shootout and the Final will be deleted with their rounds, the qualification places will no longer be fixed, and the end time will be cleared. Qualification matches can be edited again.",
  Playoff: "The end time will be cleared. Confirmed matches stay confirmed; reopen a match to correct it.",
};

/**
 * What rolling a tournament back to a stage wipes, for the confirm dialog.
 * @param {string} stage - The earlier stage the tournament goes back to
 * @returns {string}
 */
export const rollBackWipes = (stage) => ROLL_BACK_WIPES[stage] ?? "";

/**
 * Map a tournament stage to the PrimeVue Tag severity used to display it.
 * @param {string|null|undefined} stage - Tournament stage name
 * @returns {string} - Tag severity
 */
export const stageTagSeverity = (stage) => {
  switch (stage) {
    case "Preparations":
      return "secondary";
    case "Qualifications":
      return "info";
    case "Playoff":
      return "warn";
    case "Ended":
      return "success";
    default:
      return "secondary";
  }
};

/**
 * Map a participant role to the PrimeVue Tag severity used to display it.
 * @param {string|null|undefined} role - Participant role name
 * @returns {string} - Tag severity
 */
export const roleTagSeverity = (role) => {
  switch (role) {
    case "Creator":
      return "contrast";
    case "Organizer":
      return "info";
    case "Guest":
      return "secondary";
    case "Player":
      return "success";
    default:
      return "secondary";
  }
};

/**
 * How many priority positions a participant of a role may fill with tournament topics: the tournament's maximum
 * number of topics per participant, times the role's multiplier.
 * @param {object} tournament
 * @param {number} tournament.topicsPerParticipantMax - The tournament's maximum number of topics per participant
 * @param {string} role - Participant role name
 * @returns {number}
 */
export const topicsMaxFor = ({ topicsPerParticipantMax }, role) =>
  topicsPerParticipantMax * (LIMITS.tournaments.topicsMaxMultiplierPerRole[role] ?? 1);

/**
 * Where a topic of a tournament opens. Its owner edits it on its own page; anyone else views it through the
 * tournament, which the server allows once they may see it.
 * @param {object} topic
 * @param {string} topic.tournamentId - Tournament ID (GUID)
 * @param {string} topic.topicId - Topic ID (GUID)
 * @param {string|null|undefined} topic.ownerUsername - The topic's owner, when known
 * @param {string|null|undefined} currentUsername - The signed-in account's username
 * @param {object} [query] - Query for the tournament's topic page, such as the match to go back to
 * @returns {import("vue-router").RouteLocationRaw}
 */
export const tournamentTopicRoute = ({ tournamentId, topicId, ownerUsername }, currentUsername, query) =>
  sameUsername(ownerUsername, currentUsername)
    ? { name: "topic-edit", params: { id: topicId } }
    : { name: "tournament-topic", params: { tournamentId, id: topicId }, query };
