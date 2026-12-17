import { clientFailure } from "@/utils/error.js";
import { computed, ref } from "vue";

/**
 * @typedef {Object} MatchRoundState - One round of the match as `MatchRoundPanel` edits it
 * @property {number} numberInMatch - From 1
 * @property {string | null} selectedTopicId
 * @property {Record<string, boolean | null>} answers - By `"questionId::matchParticipantId"`; standard mode
 * @property {Record<string, number | null>} overrideCosts - By `"questionId::matchParticipantId"`; override mode
 * @property {boolean} isOverrideMode
 * @property {string | null} existingRoundId - Null until the round is saved
 * @property {boolean} hasChanges - Whether it changed since it was last saved or loaded
 */

const createEmptyRoundState = (numberInMatch) => ({
  numberInMatch,
  selectedTopicId: null,
  answers: {},
  overrideCosts: {},
  isOverrideMode: false,
  existingRoundId: null,
  hasChanges: false,
});

const createSavedRoundState = (round) => {
  const answersMap = {};
  const overrideCostsMap = {};
  const isOverrideMode = round.isOverrideMode || false;

  for (const answer of round.roundAnswers || []) {
    const key = `${answer.questionId}::${answer.matchParticipantId}`;
    if (isOverrideMode) {
      overrideCostsMap[key] = answer.overrideCost;
    } else {
      answersMap[key] = answer.isAnswerAccepted;
    }
  }

  return {
    numberInMatch: round.numberInMatch,
    existingRoundId: round.id,
    selectedTopicId: round.topicId,
    answers: answersMap,
    overrideCosts: overrideCostsMap,
    isOverrideMode,
    hasChanges: false,
  };
};

const validateAnswers = (answers, isOverrideMode) => {
  if (isOverrideMode) {
    return null;
  }

  const correctAnswersByQuestion = {};
  for (const answer of answers) {
    if (answer.isAnswerAccepted) {
      if (correctAnswersByQuestion[answer.questionId]) {
        return `Question has multiple correct answers. Only one correct answer is allowed per question.`;
      }
      correctAnswersByQuestion[answer.questionId] = true;
    }
  }
  return null;
};

const toAnswers = (roundState, isOverrideMode) => {
  const answers = [];

  if (isOverrideMode) {
    for (const [key, value] of Object.entries(roundState.overrideCosts)) {
      if (value !== null && value !== undefined) {
        const [questionId, participantId] = key.split("::");
        answers.push({
          questionId,
          matchParticipantId: participantId,
          overrideCost: value,
          isAnswerAccepted: null,
        });
      }
    }
  } else {
    for (const [key, value] of Object.entries(roundState.answers)) {
      if (value !== null) {
        const [questionId, participantId] = key.split("::");
        answers.push({
          questionId,
          matchParticipantId: participantId,
          isAnswerAccepted: value,
          overrideCost: null,
        });
      }
    }
  }

  return answers;
};

/**
 * The match's rounds for `useMatchViewModel`: their states, which round is played next, unsaved changes, and the
 * checks and request body for saving a round.
 * @param {Object} inputs
 * @param {() => Object | null} inputs.match - The match with its rounds, as last loaded
 * @param {() => boolean} inputs.canEdit - Whether the current user may edit the match's rounds
 * @param {() => number} inputs.roundsPerMatch - How many rounds the match's type plays
 */
export function useMatchRounds({ match, canEdit, roundsPerMatch }) {
  /** @type {import("vue").Ref<MatchRoundState[]>} */
  const roundStates = ref([]);

  // The number of rounds is fixed by the match type, so an editable match shows every round, played or not
  const initializeRoundStates = () => {
    const rounds = [...(match()?.rounds || [])].sort((a, b) => a.numberInMatch - b.numberInMatch);

    if (!canEdit()) {
      roundStates.value = rounds.map(createSavedRoundState);
      return;
    }

    const roundsByNumber = new Map(rounds.map((round) => [round.numberInMatch, round]));
    roundStates.value = Array.from({ length: roundsPerMatch() }, (_, index) => {
      const round = roundsByNumber.get(index + 1);
      return round ? createSavedRoundState(round) : createEmptyRoundState(index + 1);
    });
  };

  // After a change to the match, rebuilds the rounds from the reloaded match but keeps every round's unsaved changes,
  // except in the round whose state the change sent, unless it changed again meanwhile. A round keeping its changes
  // takes the reloaded saved round's id, so saving it creates or updates the right round.
  const refreshRoundStates = (sentState) => {
    const changedRounds = new Map(
      roundStates.value
        .filter((round) => round.hasChanges && round !== sentState)
        .map((round) => [round.numberInMatch, round]),
    );
    initializeRoundStates();
    if (!canEdit()) return;

    roundStates.value = roundStates.value.map((round) => {
      const changedRound = changedRounds.get(round.numberInMatch);
      return changedRound ? { ...changedRound, existingRoundId: round.existingRoundId } : round;
    });
  };

  const updateRoundState = (index, updatedState) => {
    roundStates.value[index] = updatedState;
  };

  // Rounds are played in order, so only the first unplayed round can be started
  const nextRoundNumber = computed(
    () => roundStates.value.find((round) => !round.existingRoundId)?.numberInMatch ?? null,
  );
  const waitsForEarlierRound = (roundState) =>
    !roundState.existingRoundId && roundState.numberInMatch !== nextRoundNumber.value;

  const hasUnsavedRounds = computed(() => roundStates.value.some((round) => round.hasChanges));

  const canDeleteRound = (index) => canEdit() && !!roundStates.value[index].existingRoundId;

  // The body for saving a round, or the check it fails as `{ result, check }`
  const buildRoundRequest = (roundState) => {
    if (!roundState.selectedTopicId) {
      return { refusal: { result: clientFailure("Select a topic before saving."), check: "topic" } };
    }

    const isOverrideMode = roundState.isOverrideMode || false;
    const answers = toAnswers(roundState, isOverrideMode);

    const validationError = validateAnswers(answers, isOverrideMode);
    if (validationError) {
      return { refusal: { result: clientFailure(validationError), check: "answers" } };
    }

    return {
      roundData: {
        numberInMatch: roundState.numberInMatch,
        topicId: roundState.selectedTopicId,
        isOverrideMode,
        answers,
      },
    };
  };

  return {
    roundStates,
    nextRoundNumber,
    hasUnsavedRounds,
    initializeRoundStates,
    refreshRoundStates,
    updateRoundState,
    waitsForEarlierRound,
    canDeleteRound,
    buildRoundRequest,
  };
}
