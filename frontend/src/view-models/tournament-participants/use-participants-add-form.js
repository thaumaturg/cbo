import { tournamentParticipantsService } from "@/services/tournament-participants-service.js";
import { clientFailure, toFormFailure } from "@/utils/error.js";
import { computed, ref, watch } from "vue";

/**
 * The add form of `useTournamentParticipantsViewModel`: a friend picked or a username typed, the role, and their
 * errors. The form starts over whenever the panel's mode changes.
 * @param {Object} inputs
 * @param {() => string} inputs.tournamentId - The tournament participants are added to
 * @param {() => boolean} inputs.readOnly - Whether the panel shows no form
 * @param {() => boolean} inputs.staffOnly - Whether only Organizers and Guests can be added
 * @param {import("vue").Ref<Object[]>} inputs.participants - Every participant; an added one is appended
 */
export function useParticipantsAddForm({ tournamentId, readOnly, staffOnly, participants }) {
  const defaultNewRole = () => (staffOnly() ? "Organizer" : "Player");

  const pickedFriend = ref(null);
  const newUsername = ref("");
  const newRole = ref(defaultNewRole());
  const isAdding = ref(false);
  const addError = ref(null);
  const addFieldErrors = ref({});
  // Which box the last add came from, so a username error shows under that box
  const lastAddWasPicked = ref(false);

  const usernameToAdd = computed(() => pickedFriend.value?.username ?? newUsername.value.trim());

  const pickerError = computed(() => (lastAddWasPicked.value ? addFieldErrors.value.username : null));
  const typedUsernameError = computed(() => (lastAddWasPicked.value ? null : addFieldErrors.value.username));

  const resetAddForm = () => {
    pickedFriend.value = null;
    newUsername.value = "";
    newRole.value = defaultNewRole();
    addError.value = null;
    addFieldErrors.value = {};
  };

  const addParticipant = async () => {
    const username = usernameToAdd.value;
    lastAddWasPicked.value = !!pickedFriend.value;

    if (!username) {
      addError.value = null;
      addFieldErrors.value = { username: "Username is required." };
      return null;
    }

    isAdding.value = true;
    addError.value = null;
    addFieldErrors.value = {};

    try {
      const result = await tournamentParticipantsService.createParticipant(tournamentId(), {
        username,
        role: newRole.value,
      });

      if (result.success) {
        participants.value.push(result.data);
        resetAddForm();
      } else {
        const failure = toFormFailure(result, ["username", "role"]);
        addError.value = failure.banner || null;
        addFieldErrors.value = failure.fieldErrors;
      }
      return result;
    } catch (error) {
      addError.value = "An unexpected error occurred. Please try again.";
      console.error("Error adding participant:", error);
      return clientFailure(addError.value);
    } finally {
      isAdding.value = false;
    }
  };

  // The roles that can be added follow the stage, so start the form over
  watch(() => [readOnly(), staffOnly()], resetAddForm);

  // Picking a friend clears the typed username, and typing a username unpicks the friend
  watch(pickedFriend, (friend) => {
    if (friend) newUsername.value = "";
  });

  watch(newUsername, (username) => {
    if (username.trim()) pickedFriend.value = null;
  });

  watch([pickedFriend, newUsername, newRole], () => {
    addFieldErrors.value = {};
  });

  return {
    pickedFriend,
    newUsername,
    newRole,
    isAdding,
    addError,
    addFieldErrors,
    usernameToAdd,
    pickerError,
    typedUsernameError,
    addParticipant,
  };
}
