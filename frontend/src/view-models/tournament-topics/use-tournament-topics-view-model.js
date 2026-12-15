import { PAGING } from "@/domain/limits.js";
import { topicService } from "@/services/topic-service.js";
import { tournamentParticipantsService } from "@/services/tournament-participants-service.js";
import { tournamentTopicsService } from "@/services/tournament-topics-service.js";
import { clientFailure } from "@/utils/error.js";
import { isPreparationsStage, topicLocksApplyIn, topicsEditMode, topicsMaxFor } from "@/utils/tournament.js";
import { sameUsername } from "@/utils/username.js";
import { useTournamentTopicRows } from "@/view-models/tournament-topics/use-tournament-topic-rows.js";
import { computed, ref } from "vue";

const UNEXPECTED_ERROR = "An unexpected error occurred. Please try again.";

/** @typedef {import("@/utils/error.js").ServiceResult} ServiceResult */

/**
 * @typedef {Object} TournamentTopicRow - One row of the My Topics table
 * @property {string} key - The topic's id, or `empty-slot-N` for an empty slot
 * @property {string} [topicId] - Absent on an empty slot
 * @property {string} [title]
 * @property {string | null} [unremovableReason] - Set on a topic played in this tournament, which can't be removed
 * @property {true} [isEmptySlot] - Set on a priority position without a topic
 */

/**
 * The state, rules and actions of a tournament's My Topics panel (`TournamentTopicsPanel.vue`): the topics the
 * current user brings, in priority order with empty slots, adding, removing and reordering them, and locking them
 * again once unlocked. Built from `useTournamentTopicRows`.
 *
 * Every change saves at once. It uses no component APIs, so the view reacts to what the actions return with toasts.
 * It loads nothing by itself; the view calls `load` whenever the tournament or its stage changes.
 *
 * @example
 * const vm = reactive(
 *   useTournamentTopicsViewModel({
 *     tournament: () => props.tournament,
 *     currentUsername: () => authStore.userName,
 *   }),
 * );
 *
 * @param {Object} inputs - The panel's inputs, as getters so that the view model follows them
 * @param {() => Object} inputs.tournament - The tournament; its `id`, `currentStage`, `currentUserRole`,
 *   `topicsPerParticipantMax` and `topicsPerParticipantMin` are read
 * @param {() => string | null} inputs.currentUsername - The signed-in user's username, to find them among the
 *   participants for their lock state
 * @returns {{
 *   list: import("vue").Ref<TournamentTopicRow[]>,
 *   searchQuery: import("vue").Ref<string | Object>,
 *   filteredTopics: import("vue").Ref<Object[]>,
 *   isLoading: import("vue").Ref<boolean>,
 *   isSaving: import("vue").Ref<boolean>,
 *   isLocking: import("vue").Ref<boolean>,
 *   loadError: import("vue").Ref<string | null>,
 *   myParticipant: import("vue").Ref<Object | null>,
 *   maxTopics: import("vue").ComputedRef<number>,
 *   minTopics: import("vue").ComputedRef<number>,
 *   isFull: import("vue").ComputedRef<boolean>,
 *   isOverLimit: import("vue").ComputedRef<boolean>,
 *   isBusy: import("vue").ComputedRef<boolean>,
 *   isInPreparations: import("vue").ComputedRef<boolean>,
 *   showsLock: import("vue").ComputedRef<boolean>,
 *   canEdit: import("vue").ComputedRef<boolean>,
 *   canArrange: import("vue").ComputedRef<boolean>,
 *   availableTopics: import("vue").ComputedRef<Object[]>,
 *   load: () => Promise<ServiceResult>,
 *   searchTopics: (query: string) => void,
 *   addTopic: (topic: Object | null | undefined) => Promise<ServiceResult | undefined>,
 *   addEmptySlot: () => Promise<ServiceResult | undefined>,
 *   removeRow: (index: number) => Promise<ServiceResult | undefined>,
 *   reorder: (rows: TournamentTopicRow[]) => Promise<ServiceResult | undefined>,
 *   lockMyTopics: () => Promise<ServiceResult | undefined>,
 * }} - The view wraps it once in `reactive()`.
 *
 *   State: `list` is the tournament topics in priority order, with empty slots taking positions between them.
 *   `searchQuery` is bound to the search box and `filteredTopics` are its suggestions. `isLoading`, `isSaving` and
 *   `isLocking` are set while their action runs; `loadError` is the panel's banner after a failed load, which also
 *   blocks editing. `myParticipant` is the current user as a participant, loaded only while locks apply, else null.
 *
 *   Derived: `maxTopics` is the most the user's role may bring and `minTopics` the suggested minimum. `isFull` is
 *   whether the list has reached the maximum and `isOverLimit` whether it's beyond it. `isBusy` is set while loading,
 *   saving or locking. `isInPreparations` is whether the tournament is in Preparations. `showsLock` is whether to show
 *   the lock banner: locks apply at the stage and the user is a participant. `canEdit` is whether topics can be added,
 *   and `canArrange` adds removing, reordering and empty slots. `availableTopics` are the owned topics not listed yet.
 *
 *   Actions:
 *   - `load` loads the list, the owned topics and, while locks apply, the participants. It resolves to the first
 *     failed envelope, after clearing the list and setting `loadError`; or to a `clientFailure` when it threw, with
 *     `loadError` saying so; or else to the list's envelope.
 *   - `searchTopics` sets `filteredTopics` to the available topics whose title contains the query, ignoring case.
 *   - `addTopic`, `addEmptySlot`, `removeRow` and `reorder` change the list and save it. They resolve to undefined
 *     without a change when they don't apply: the list is full, a played row would be removed, or something is busy.
 *     `addTopic` always clears `searchQuery` first. Otherwise they resolve to what the save resolved to: undefined
 *     without a request when only trailing empty slots changed, else the service envelope, or a `clientFailure` when
 *     the call threw. After a failed save the list reloads from the server.
 *   - `lockMyTopics` locks the user's topics again. It resolves to undefined without a request while busy or when the
 *     user isn't a participant. Otherwise, whatever the outcome, it then reloads the list, and resolves to the service
 *     envelope, or to a `clientFailure` when the call threw.
 */
export function useTournamentTopicsViewModel({ tournament, currentUsername }) {
  const { createEmptySlot, toTopicRow, buildList, toPayload } = useTournamentTopicRows();

  // The tournament topics in priority order, with empty slots taking positions between them
  const list = ref([]);
  const ownedTopics = ref([]);
  const searchQuery = ref("");
  const filteredTopics = ref([]);
  const isLoading = ref(false);
  const isSaving = ref(false);
  const isLocking = ref(false);
  const loadError = ref(null);
  // The current user as a participant, for their lock state: loaded only while locks apply
  const myParticipant = ref(null);

  // What the server holds, so changes that only touch trailing empty slots skip the request
  let savedPayload = "[]";

  // A role change or a lower maximum in the settings can leave the list over the limit; the server still takes removals
  const maxTopics = computed(() => topicsMaxFor(tournament(), tournament().currentUserRole));
  const minTopics = computed(() => tournament().topicsPerParticipantMin);
  const isFull = computed(() => list.value.length >= maxTopics.value);
  const isOverLimit = computed(() => list.value.length > maxTopics.value);
  const isBusy = computed(() => isLoading.value || isSaving.value || isLocking.value);

  const isInPreparations = computed(() => isPreparationsStage(tournament().currentStage));
  const showsLock = computed(() => topicLocksApplyIn(tournament().currentStage) && myParticipant.value !== null);
  const mode = computed(() => topicsEditMode(tournament().currentStage, myParticipant.value?.areTopicsLocked ?? true));
  const canEdit = computed(() => mode.value !== "read-only" && !loadError.value);
  const canArrange = computed(() => canEdit.value && mode.value === "full");

  const availableTopics = computed(() => {
    const listedIds = new Set(list.value.map((row) => row.topicId));
    return ownedTopics.value.filter((topic) => !listedIds.has(topic.id));
  });

  // Without the server's list, any save would overwrite it, so a failed load also blocks editing
  const load = async () => {
    isLoading.value = true;
    loadError.value = null;

    try {
      // Loads one page of owned topics at the server's maximum page size, and suggests only those (ADR-0008)
      const [myResult, ownedResult, participantsResult] = await Promise.all([
        tournamentTopicsService.getMyTopics(tournament().id),
        topicService.getTopics({ pageSize: PAGING.maxPageSize, isOwner: true }),
        topicLocksApplyIn(tournament().currentStage)
          ? tournamentParticipantsService.getAllParticipants(tournament().id)
          : { success: true, data: [] },
      ]);
      const failed = [myResult, ownedResult, participantsResult].find((result) => !result.success);
      if (failed) {
        list.value = [];
        myParticipant.value = null;
        loadError.value = failed.message;
        return failed;
      }

      ownedTopics.value = ownedResult.data.items;
      myParticipant.value = participantsResult.data.find((p) => sameUsername(p.username, currentUsername())) ?? null;
      list.value = buildList(myResult.data, ownedTopics.value);
      savedPayload = JSON.stringify(toPayload(list.value));
      return myResult;
    } catch (error) {
      list.value = [];
      myParticipant.value = null;
      loadError.value = "Failed to load your topics. Please try again.";
      console.error("Error fetching tournament topics:", error);
      return clientFailure(loadError.value);
    } finally {
      isLoading.value = false;
    }
  };

  // Keeps the local list on success, so a trailing empty slot stays on screen
  const save = async () => {
    const payload = toPayload(list.value);
    const serialized = JSON.stringify(payload);
    if (serialized === savedPayload) return;

    isSaving.value = true;
    let result;

    try {
      result = await tournamentTopicsService.setMyTopics(tournament().id, payload);
      if (result.success) {
        savedPayload = serialized;
      }
    } catch (error) {
      result = clientFailure(UNEXPECTED_ERROR);
      console.error("Error saving tournament topics:", error);
    } finally {
      isSaving.value = false;
    }

    if (!result.success) await load();
    return result;
  };

  const searchTopics = (query) => {
    const lowerQuery = query.toLowerCase();
    filteredTopics.value = availableTopics.value.filter((topic) => topic.title.toLowerCase().includes(lowerQuery));
  };

  const addTopic = async (topic) => {
    searchQuery.value = "";
    if (!topic || isFull.value || isBusy.value) return;

    list.value = [...list.value, toTopicRow(topic)];
    return save();
  };

  const addEmptySlot = async () => {
    if (isFull.value || isBusy.value) return;

    list.value = [...list.value, createEmptySlot()];
    return save();
  };

  const removeRow = async (index) => {
    if (isBusy.value || list.value[index]?.unremovableReason) return;

    list.value = list.value.filter((_, i) => i !== index);
    return save();
  };

  const reorder = async (rows) => {
    if (isBusy.value) return;

    list.value = rows;
    return save();
  };

  // Reloads either way: the list drops trailing empty slots that locked topics can't add after
  const lockMyTopics = async () => {
    if (isBusy.value || !myParticipant.value) return;

    isLocking.value = true;
    let result;

    try {
      result = await tournamentParticipantsService.lockTopics(tournament().id, myParticipant.value.id);
    } catch (error) {
      result = clientFailure(UNEXPECTED_ERROR);
      console.error("Error locking topics:", error);
    } finally {
      isLocking.value = false;
    }

    await load();
    return result;
  };

  return {
    list,
    searchQuery,
    filteredTopics,
    isLoading,
    isSaving,
    isLocking,
    loadError,
    myParticipant,
    maxTopics,
    minTopics,
    isFull,
    isOverLimit,
    isBusy,
    isInPreparations,
    showsLock,
    canEdit,
    canArrange,
    availableTopics,
    load,
    searchTopics,
    addTopic,
    addEmptySlot,
    removeRow,
    reorder,
    lockMyTopics,
  };
}
