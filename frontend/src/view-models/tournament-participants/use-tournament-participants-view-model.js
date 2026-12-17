import { tournamentParticipantsService } from "@/services/tournament-participants-service.js";
import { UNEXPECTED_ERROR, clientFailure } from "@/utils/error.js";
import { isPreparationsStage, topicLocksApplyIn } from "@/utils/tournament.js";
import { useParticipantsAddForm } from "@/view-models/tournament-participants/use-participants-add-form.js";
import { useParticipantsRoster } from "@/view-models/tournament-participants/use-participants-roster.js";
import { computed, ref } from "vue";

// Every role a participant can be given; the Players' Role Select offers all of them
export const roleOptions = [
  { label: "Organizer", value: "Organizer" },
  { label: "Guest", value: "Guest" },
  { label: "Player", value: "Player" },
];

/** @typedef {import("@/utils/error.js").ServiceResult} ServiceResult */

/**
 * The state, rules and actions of a tournament's participants panel (`TournamentParticipantsPanel.vue`): the staff
 * and Players tables, adding and removing participants, changing their roles, locking and unlocking their topics,
 * and the Players' seeding. Built from `useParticipantsRoster` and `useParticipantsAddForm`.
 *
 * It uses no component APIs, so the view reacts to what the actions return with toasts, the remove dialog and the
 * focus after an add. It loads nothing by itself; the view calls `load` whenever the tournament or its stage changes.
 *
 * @example
 * const vm = reactive(
 *   useTournamentParticipantsViewModel({
 *     tournament: () => props.tournament,
 *     readOnly: () => props.readOnly,
 *     staffOnly: () => props.staffOnly,
 *   }),
 * );
 *
 * @param {Object} inputs - The panel's inputs, as getters so that the view model follows them
 * @param {() => Object} inputs.tournament - The tournament; its `id`, `tournamentSize`, `currentStage` and
 *   `currentUserRole` are read
 * @param {() => boolean} inputs.readOnly - Whether nothing can be managed: no add form, no role or remove controls
 * @param {() => boolean} inputs.staffOnly - Whether only Organizers and Guests can be added, removed or switched
 *   between the two: the tournament has started
 * @returns {{
 *   participants: import("vue").Ref<Object[]>,
 *   isLoading: import("vue").Ref<boolean>,
 *   isAdding: import("vue").Ref<boolean>,
 *   isSavingSeeding: import("vue").Ref<boolean>,
 *   isChangingRole: import("vue").Ref<boolean>,
 *   roleSelectsVersion: import("vue").Ref<number>,
 *   loadError: import("vue").Ref<string | null>,
 *   addError: import("vue").Ref<string | null>,
 *   addFieldErrors: import("vue").Ref<{ username?: string, role?: string }>,
 *   pickedFriend: import("vue").Ref<{ username: string } | null>,
 *   newUsername: import("vue").Ref<string>,
 *   newRole: import("vue").Ref<"Organizer" | "Guest" | "Player">,
 *   changingTopicLockId: import("vue").Ref<string | null>,
 *   assignableRoleOptions: import("vue").ComputedRef<{ label: string, value: string }[]>,
 *   staff: import("vue").ComputedRef<Object[]>,
 *   players: import("vue").ComputedRef<Object[]>,
 *   canManagePlayers: import("vue").ComputedRef<boolean>,
 *   canReorderPlayers: import("vue").ComputedRef<boolean>,
 *   isRoleSelectDisabled: import("vue").ComputedRef<boolean>,
 *   organizerCount: import("vue").ComputedRef<number>,
 *   guestCount: import("vue").ComputedRef<number>,
 *   participantsMax: import("vue").ComputedRef<number>,
 *   showPlayedTopics: import("vue").ComputedRef<boolean>,
 *   totalTopicsCount: import("vue").ComputedRef<number>,
 *   totalPlayedTopicsCount: import("vue").ComputedRef<number>,
 *   showTopicLocks: import("vue").ComputedRef<boolean>,
 *   canChangeTopicLocks: import("vue").ComputedRef<boolean>,
 *   participantUsernames: import("vue").ComputedRef<string[]>,
 *   usernameToAdd: import("vue").ComputedRef<string>,
 *   pickerError: import("vue").ComputedRef<string | null | undefined>,
 *   typedUsernameError: import("vue").ComputedRef<string | null | undefined>,
 *   load: () => Promise<ServiceResult | null>,
 *   addParticipant: () => Promise<ServiceResult | null>,
 *   isRemoveBlocked: (participant: Object) => boolean,
 *   canRemoveParticipant: (participant: Object) => boolean,
 *   removeParticipant: (participant: Object) => Promise<ServiceResult>,
 *   changeRole: (participant: Object, role: string) => Promise<ServiceResult | undefined>,
 *   changeTopicLock: (participant: Object) => Promise<ServiceResult | undefined>,
 *   reorderPlayers: (rows: Object[]) => Promise<ServiceResult | undefined>,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `participants` are all of the tournament's participants, of every role, as last loaded or changed.
 *   `isLoading` is set while they load and `loadError` is the panel's banner after a failed load. `isAdding` is set
 *   while a participant is added, and `isSavingSeeding` and `isChangingRole` while their action runs, including its
 *   follow-up reload. `roleSelectsVersion` goes up after every role change; the view keys the role Selects with it,
 *   because a Select keeps the picked role even when the change fails. `pickedFriend`, `newUsername` and `newRole` are
 *   bound to the add form; picking a friend clears the typed username and typing one unpicks the friend. `addError` is
 *   the add form's banner and `addFieldErrors` its errors per field; editing the form clears the field errors only.
 *   `changingTopicLockId` is the participant whose topics are being locked or unlocked. The form starts over when
 *   `readOnly` or `staffOnly` changes.
 *
 *   Derived: `assignableRoleOptions` are the roles that can be added or switched to: Organizer and Guest only when
 *   `staffOnly`. `staff` lists the Creator, then Organizers, then Guests, each by username; `players` lists the
 *   Players by seed, then username. `canManagePlayers` is whether Players can be added, removed or have their role
 *   changed, and `canReorderPlayers` adds that there are at least two. `isRoleSelectDisabled` is set while a role
 *   change or a seeding save runs. `organizerCount`, `guestCount`, `participantsMax` and the topic totals make the
 *   heading. `showPlayedTopics` is false in Preparations. `showTopicLocks` is whether topic locks apply at the stage,
 *   and `canChangeTopicLocks` adds that the current user is the Creator. `participantUsernames` is whom the friend
 *   picker leaves out. `usernameToAdd` is the picked friend's username, else the typed one trimmed. `pickerError` and
 *   `typedUsernameError` show the username error under the box the last add came from.
 *
 *   Actions:
 *   - `load` loads every participant. It resolves to null when a newer load started meanwhile, having changed
 *     nothing. Otherwise it resolves to the service envelope, or to a `clientFailure` when the call threw; either way
 *     a failure sets `loadError`.
 *   - `addParticipant` adds `usernameToAdd` with `newRole`. It resolves to null without a request when there's no
 *     username, after setting the username error. Otherwise it resolves to the service envelope, after appending the
 *     participant and resetting the form on success, or after setting `addError` and `addFieldErrors` on failure; or
 *     to a `clientFailure` when the call threw, with `addError` saying so.
 *   - `isRemoveBlocked` is whether a participant can't be removed because a round has played one of their topics,
 *     once started. `canRemoveParticipant` adds that the Creator is never removed.
 *   - `removeParticipant` removes a participant, reloads the list on success, and resolves to the service envelope.
 *   - `changeRole` gives a participant another role. It resolves to undefined without a request when the role is the
 *     same or the role Selects are disabled. Otherwise, whatever the outcome, it then reloads the list and bumps
 *     `roleSelectsVersion`, and resolves to the service envelope.
 *   - `changeTopicLock` unlocks a participant's topics when they're locked, else locks them. It resolves to undefined
 *     without a request while another change runs. Otherwise it resolves to the service envelope, after replacing
 *     the participant on success or reloading the list on failure.
 *   - `reorderPlayers` saves the Players in the given order as their seeds, renumbering the rows at once. It resolves
 *     to undefined without a request while a seeding save or a role change runs. Otherwise it resolves to the
 *     service envelope, after applying the returned seeds on success or reloading the list on failure.
 *   - `removeParticipant`, `changeRole`, `changeTopicLock` and `reorderPlayers` resolve to a `clientFailure` when
 *     the call threw. Only `reorderPlayers` then reloads the list, besides `changeRole`, which always does.
 */
export function useTournamentParticipantsViewModel({ tournament, readOnly, staffOnly }) {
  const participants = ref([]);
  const isLoading = ref(false);
  const isSavingSeeding = ref(false);
  const isChangingRole = ref(false);
  // Select keeps the picked role even when the change fails, so its key changes to show the saved role again
  const roleSelectsVersion = ref(0);
  const loadError = ref(null);
  // The participant whose topics are being locked or unlocked
  const changingTopicLockId = ref(null);

  // Players are fixed once the tournament has started
  const assignableRoleOptions = computed(() =>
    staffOnly() ? roleOptions.filter((option) => option.value !== "Player") : roleOptions,
  );

  const {
    staff,
    players,
    organizerCount,
    guestCount,
    participantsMax,
    totalTopicsCount,
    totalPlayedTopicsCount,
    participantUsernames,
  } = useParticipantsRoster({ participants, tournament });

  const {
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
  } = useParticipantsAddForm({ tournamentId: () => tournament().id, readOnly, staffOnly, participants });

  const canManagePlayers = computed(() => !readOnly() && !staffOnly());
  const canReorderPlayers = computed(() => canManagePlayers.value && players.value.length > 1);
  const isRoleSelectDisabled = computed(() => isChangingRole.value || isSavingSeeding.value);

  // Once started, someone whose topic a round has played stays
  const isRemoveBlocked = (participant) => staffOnly() && participant.playedTopicsCount > 0;
  const canRemoveParticipant = (participant) => participant.role !== "Creator" && !isRemoveBlocked(participant);

  // No topic can be played before Qualifications start
  const showPlayedTopics = computed(() => !isPreparationsStage(tournament().currentStage));

  // Topics are Locked only once started until ended, and only the Creator unlocks them
  const showTopicLocks = computed(() => topicLocksApplyIn(tournament().currentStage));
  const canChangeTopicLocks = computed(() => showTopicLocks.value && tournament().currentUserRole === "Creator");

  // A role change, a stage change or another tournament can start a load while one runs; only the latest one counts
  let latestLoad = 0;

  const load = async () => {
    const thisLoad = ++latestLoad;
    const isCurrent = () => thisLoad === latestLoad;
    isLoading.value = true;
    loadError.value = null;

    try {
      const result = await tournamentParticipantsService.getAllParticipants(tournament().id);
      if (!isCurrent()) return null;

      if (result.success) {
        participants.value = result.data;
      } else {
        loadError.value = result.message;
      }
      return result;
    } catch (error) {
      console.error("Error fetching participants:", error);
      if (!isCurrent()) return null;

      loadError.value = "Failed to load participants. Please try again.";
      return clientFailure(loadError.value);
    } finally {
      if (isCurrent()) isLoading.value = false;
    }
  };

  const removeParticipant = async (participant) => {
    try {
      const result = await tournamentParticipantsService.deleteParticipant(tournament().id, participant.id);

      if (result.success) {
        await load();
      }
      return result;
    } catch (error) {
      console.error("Error removing participant:", error);
      return clientFailure(UNEXPECTED_ERROR);
    }
  };

  const changeRole = async (participant, role) => {
    if (role === participant.role || isRoleSelectDisabled.value) return;

    isChangingRole.value = true;

    try {
      return await tournamentParticipantsService.updateParticipant(tournament().id, participant.id, { role });
    } catch (error) {
      console.error("Error changing participant role:", error);
      return clientFailure(UNEXPECTED_ERROR);
    } finally {
      // Seeds follow a role change, and a failed change shows the old role again
      await load();
      roleSelectsVersion.value++;
      isChangingRole.value = false;
    }
  };

  const changeTopicLock = async (participant) => {
    if (changingTopicLockId.value) return;

    const unlocking = participant.areTopicsLocked;
    changingTopicLockId.value = participant.id;

    try {
      const result = unlocking
        ? await tournamentParticipantsService.unlockTopics(tournament().id, participant.id)
        : await tournamentParticipantsService.lockTopics(tournament().id, participant.id);

      if (result.success) {
        participants.value = participants.value.map((p) => (p.id === result.data.id ? result.data : p));
      } else {
        await load();
      }
      return result;
    } catch (error) {
      console.error("Error changing topic lock:", error);
      return clientFailure(UNEXPECTED_ERROR);
    } finally {
      changingTopicLockId.value = null;
    }
  };

  const reorderPlayers = async (rows) => {
    if (isSavingSeeding.value || isChangingRole.value) return;

    const orderedIds = rows.map((p) => p.id);

    // Optimistically apply the new order; participants share object refs with the reordered rows
    rows.forEach((player, index) => {
      player.seed = index + 1;
    });

    isSavingSeeding.value = true;

    try {
      const result = await tournamentParticipantsService.updateSeeding(tournament().id, orderedIds);

      if (result.success) {
        const playersById = new Map(result.data.map((p) => [p.id, p]));
        participants.value = participants.value.map((p) => playersById.get(p.id) ?? p);
      } else {
        await load();
      }
      return result;
    } catch (error) {
      console.error("Error updating seeding:", error);
      await load();
      return clientFailure(UNEXPECTED_ERROR);
    } finally {
      isSavingSeeding.value = false;
    }
  };

  return {
    participants,
    isLoading,
    isAdding,
    isSavingSeeding,
    isChangingRole,
    roleSelectsVersion,
    loadError,
    addError,
    addFieldErrors,
    pickedFriend,
    newUsername,
    newRole,
    changingTopicLockId,
    assignableRoleOptions,
    staff,
    players,
    canManagePlayers,
    canReorderPlayers,
    isRoleSelectDisabled,
    organizerCount,
    guestCount,
    participantsMax,
    showPlayedTopics,
    totalTopicsCount,
    totalPlayedTopicsCount,
    showTopicLocks,
    canChangeTopicLocks,
    participantUsernames,
    usernameToAdd,
    pickerError,
    typedUsernameError,
    load,
    addParticipant,
    isRemoveBlocked,
    canRemoveParticipant,
    removeParticipant,
    changeRole,
    changeTopicLock,
    reorderPlayers,
  };
}
