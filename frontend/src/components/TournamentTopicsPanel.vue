<script setup>
import TopicsTable from "@/components/TopicsTable.vue";
import { PAGING } from "@/domain/limits.js";
import { topicService } from "@/services/topic-service.js";
import { tournamentParticipantsService } from "@/services/tournament-participants-service.js";
import { tournamentTopicsService } from "@/services/tournament-topics-service.js";
import { useAuthStore } from "@/stores/auth.js";
import { useNotify } from "@/utils/notify.js";
import { isPreparationsStage, topicLocksApplyIn, topicsEditMode, topicsMaxFor } from "@/utils/tournament.js";
import { sameUsername } from "@/utils/username.js";
import AutoComplete from "primevue/autocomplete";
import Button from "primevue/button";
import Message from "primevue/message";
import { computed, ref, watch } from "vue";

const props = defineProps({
  tournament: {
    type: Object,
    required: true,
  },
});

const notify = useNotify();
const authStore = useAuthStore();

const PINNED_REASON = "Played in this tournament, so it stays at this position";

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
const maxTopics = computed(() => topicsMaxFor(props.tournament, props.tournament.currentUserRole));
const minTopics = computed(() => props.tournament.topicsPerParticipantMin);
const isFull = computed(() => list.value.length >= maxTopics.value);
const isOverLimit = computed(() => list.value.length > maxTopics.value);
const isBusy = computed(() => isLoading.value || isSaving.value || isLocking.value);

const isInPreparations = computed(() => isPreparationsStage(props.tournament.currentStage));
const showsLock = computed(() => topicLocksApplyIn(props.tournament.currentStage) && myParticipant.value !== null);
const mode = computed(() =>
  topicsEditMode(props.tournament.currentStage, myParticipant.value?.areTopicsLocked ?? true),
);
const canEdit = computed(() => mode.value !== "read-only" && !loadError.value);
const canArrange = computed(() => canEdit.value && mode.value === "full");

const availableTopics = computed(() => {
  const listedIds = new Set(list.value.map((row) => row.topicId));
  return ownedTopics.value.filter((topic) => !listedIds.has(topic.id));
});

let emptySlotCounter = 0;
const createEmptySlot = () => ({ key: `empty-slot-${emptySlotCounter++}`, isEmptySlot: true });

const toTopicRow = (topic, isPlayedInTournament = false) => ({
  ...topic,
  key: topic.id,
  topicId: topic.id,
  pinnedReason: isPlayedInTournament ? PINNED_REASON : null,
});

const buildList = (dtos) => {
  const ownedById = new Map(ownedTopics.value.map((topic) => [topic.id, topic]));
  const sorted = [...dtos].sort((a, b) => a.priorityIndex - b.priorityIndex);
  const rows = [];
  for (const dto of sorted) {
    while (rows.length < dto.priorityIndex) {
      rows.push(createEmptySlot());
    }
    rows.push(
      toTopicRow(ownedById.get(dto.topicId) ?? { id: dto.topicId, title: dto.topicTitle }, dto.isPlayedInTournament),
    );
  }
  return rows;
};

const toPayload = (rows) =>
  rows
    .map((row, index) => ({ row, index }))
    .filter(({ row }) => !row.isEmptySlot)
    .map(({ row, index }) => ({ topicId: row.topicId, priorityIndex: index }));

// Without the server's list, any save would overwrite it, so a failed load also blocks editing
const load = async () => {
  isLoading.value = true;
  loadError.value = null;

  try {
    // Loads one page of owned topics at the server's maximum page size, and suggests only those (ADR-0008)
    const [myResult, ownedResult, participantsResult] = await Promise.all([
      tournamentTopicsService.getMyTopics(props.tournament.id),
      topicService.getTopics({ pageSize: PAGING.maxPageSize, isOwner: true }),
      topicLocksApplyIn(props.tournament.currentStage)
        ? tournamentParticipantsService.getAllParticipants(props.tournament.id)
        : { success: true, data: [] },
    ]);
    const failed = [myResult, ownedResult, participantsResult].find((result) => !result.success);
    if (failed) {
      list.value = [];
      myParticipant.value = null;
      loadError.value = failed.message;
      return;
    }

    ownedTopics.value = ownedResult.data.items;
    myParticipant.value = participantsResult.data.find((p) => sameUsername(p.username, authStore.userName)) ?? null;
    list.value = buildList(myResult.data);
    savedPayload = JSON.stringify(toPayload(list.value));
  } catch (error) {
    list.value = [];
    myParticipant.value = null;
    loadError.value = "Failed to load your topics. Please try again.";
    console.error("Error fetching tournament topics:", error);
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
  let failed = false;

  try {
    const result = await tournamentTopicsService.setMyTopics(props.tournament.id, payload);
    if (result.success) {
      savedPayload = serialized;
    } else {
      failed = true;
      notify.error("Save Failed", result.message);
    }
  } catch (error) {
    failed = true;
    notify.error("Save Failed", "An unexpected error occurred. Please try again.");
    console.error("Error saving tournament topics:", error);
  } finally {
    isSaving.value = false;
  }

  if (failed) await load();
};

const searchTopics = (event) => {
  const query = event.query.toLowerCase();
  filteredTopics.value = availableTopics.value.filter((topic) => topic.title.toLowerCase().includes(query));
};

const addTopic = (event) => {
  const topic = event.value;
  searchQuery.value = "";
  if (!topic || isFull.value || isBusy.value) return;

  list.value = [...list.value, toTopicRow(topic)];
  save();
};

const addEmptySlot = () => {
  if (isFull.value || isBusy.value) return;

  list.value = [...list.value, createEmptySlot()];
  save();
};

// A pinned row further down keeps its position, so the removed row leaves an empty slot instead
const removeRow = (index) => {
  if (isBusy.value || list.value[index]?.pinnedReason) return;

  const isPinnedRowAfter = list.value.slice(index + 1).some((row) => row.pinnedReason);
  list.value = isPinnedRowAfter
    ? list.value.map((row, i) => (i === index ? createEmptySlot() : row))
    : list.value.filter((_, i) => i !== index);
  save();
};

// Pinned rows stay where they were, and the other rows take the remaining positions in their new order
const reorder = (rows) => {
  if (isBusy.value) return;

  const movable = rows.filter((row) => !row.pinnedReason);
  list.value = list.value.map((row) => (row.pinnedReason ? row : movable.shift()));
  save();
};

// Reloads either way: the list drops trailing empty slots that locked topics can't add after
const lockMyTopics = async () => {
  if (isBusy.value || !myParticipant.value) return;

  isLocking.value = true;

  try {
    const result = await tournamentParticipantsService.lockTopics(props.tournament.id, myParticipant.value.id);
    if (result.success) {
      notify.success("Topics locked", "Your topics can be played again.");
    } else {
      notify.error("Lock Topics Failed", result.message);
    }
  } catch (error) {
    notify.error("Lock Topics Failed", "An unexpected error occurred. Please try again.");
    console.error("Error locking topics:", error);
  } finally {
    isLocking.value = false;
  }

  await load();
};

// Each stage allows different changes, so reload with the stage too
watch(() => [props.tournament.id, props.tournament.currentStage], load, { immediate: true });
</script>

<template>
  <div class="flex flex-col gap-4">
    <Message v-if="loadError" severity="error">{{ loadError }}</Message>

    <Message v-if="showsLock && myParticipant.areTopicsLocked" severity="secondary" icon="pi pi-lock">
      Your topics are locked. You can only add topics after your last one. To reorder or remove them, ask the
      tournament's creator to unlock them.
    </Message>
    <Message v-else-if="showsLock" severity="warn" icon="pi pi-lock-open">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <span>
          Your topics are unlocked, so none of them can be played until they're locked again. Topics played in this
          tournament stay at their positions.
        </span>
        <Button
          label="Lock my topics"
          icon="pi pi-lock"
          size="small"
          :loading="isLocking"
          :disabled="isBusy"
          @click="lockMyTopics"
        />
      </div>
    </Message>

    <Message :severity="isFull ? 'warn' : 'info'">
      {{ list.length }} / {{ maxTopics }} positions used.
      <span class="opacity-75">Suggested minimum: {{ minTopics }} (not required).</span>
      <template v-if="isOverLimit && canArrange">
        <br />
        Your role lets you bring at most {{ maxTopics }}. Remove topics or empty slots to get within it{{
          isInPreparations ? ", or the qualifications can't start" : ""
        }}.
      </template>
    </Message>

    <!-- Add Topic -->
    <div v-if="canEdit" class="flex flex-col gap-2">
      <div class="flex gap-2">
        <AutoComplete
          v-model="searchQuery"
          :suggestions="filteredTopics"
          optionLabel="title"
          placeholder="Search your topics…"
          aria-label="Search your topics"
          class="flex-1"
          :disabled="isFull || isBusy"
          dropdown
          forceSelection
          @complete="searchTopics"
          @option-select="addTopic"
        >
          <template #empty>
            <div class="p-2 text-gray-500 dark:text-gray-400">
              {{
                availableTopics.length === 0
                  ? "All your topics are already in this tournament"
                  : "No matching topics found"
              }}
            </div>
          </template>
        </AutoComplete>
        <Button
          v-if="canArrange"
          label="Add empty slot"
          icon="pi pi-minus-circle"
          severity="secondary"
          outlined
          class="shrink-0"
          :disabled="isFull || isBusy"
          v-tooltip.bottom="'Reserve a priority position without a topic'"
          @click="addEmptySlot"
        />
      </div>
      <Message v-if="isFull" severity="warn" variant="simple" size="small">Maximum reached ({{ maxTopics }})</Message>
      <span v-if="canArrange && list.length > 1" class="text-xs text-gray-500 dark:text-gray-400">
        Drag rows by the handle to change the priority of the topics you bring.
      </span>
    </div>

    <TopicsTable
      :topics="list"
      :loading="isLoading"
      :disabled="isSaving"
      :reorderable="canArrange"
      :removable="canArrange"
      showPosition
      dataKey="key"
      emptyMessage="You don't bring any topics to this tournament yet"
      @reorder="reorder"
      @remove="removeRow"
    />
  </div>
</template>
