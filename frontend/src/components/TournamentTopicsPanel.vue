<script setup>
import TopicsTable from "@/components/TopicsTable.vue";
import { useDelayedSave } from "@/composables/use-delayed-save.js";
import { useAuthStore } from "@/stores/auth.js";
import { useNotify } from "@/utils/notify.js";
import { useTournamentTopicsViewModel } from "@/view-models/tournament-topics/use-tournament-topics-view-model.js";
import AutoComplete from "primevue/autocomplete";
import Button from "primevue/button";
import Message from "primevue/message";
import { reactive, watch } from "vue";

const props = defineProps({
  tournament: {
    type: Object,
    required: true,
  },
});

const notify = useNotify();
const authStore = useAuthStore();

const vm = reactive(
  useTournamentTopicsViewModel({
    tournament: () => props.tournament,
    currentUsername: () => authStore.userName,
  }),
);

const notifySaveFailure = (result) => {
  if (result && !result.success) {
    notify.error("Save Failed", result.message);
  }
};

const onAddTopic = async (topic) => notifySaveFailure(await vm.addTopic(topic));
const onAddEmptySlot = async () => notifySaveFailure(await vm.addEmptySlot());
const onRemoveRow = async (index) => notifySaveFailure(await vm.removeRow(index));
const onReorder = async (rows) => notifySaveFailure(await vm.reorder(rows));

const movesSave = useDelayedSave(async () => {
  const result = await vm.saveMoves();
  notifySaveFailure(result);
  return result;
});
const onMove = (index, offset) => {
  if (vm.moveRow(index, offset)) movesSave.schedule();
};

const onLockMyTopics = async () => {
  // Once locked, the topics can't be moved anymore
  const movesResult = await movesSave.flush();
  if (movesResult && !movesResult.success) return;

  const result = await vm.lockMyTopics();
  if (!result) return;

  if (result.success) {
    notify.success("Topics locked", "Your topics can be played again.");
  } else {
    notify.error("Lock Topics Failed", result.message);
  }
};

// Each stage allows different changes, so reload with the stage too
watch(
  () => [props.tournament.id, props.tournament.currentStage],
  () => vm.load(),
  { immediate: true },
);
</script>

<template>
  <div class="flex flex-col gap-4">
    <Message v-if="vm.loadError" severity="error">{{ vm.loadError }}</Message>

    <Message v-if="vm.showsLock && vm.myParticipant.areTopicsLocked" severity="secondary" icon="pi pi-lock">
      Your topics are locked. You can only add topics after your last one. To reorder or remove them, ask the
      tournament's creator to unlock them.
    </Message>
    <Message v-else-if="vm.showsLock" severity="warn" icon="pi pi-lock-open">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <span>
          Your topics are unlocked, so none of them can be played until they're locked again. Topics played in this
          tournament can be moved but not removed.
        </span>
        <Button
          label="Lock my topics"
          icon="pi pi-lock"
          size="small"
          :loading="vm.isLocking"
          :disabled="vm.isBusy"
          @click="onLockMyTopics"
        />
      </div>
    </Message>

    <Message :severity="vm.isFull ? 'warn' : 'info'">
      {{ vm.list.length }} / {{ vm.maxTopics }} positions used.
      <template v-if="vm.isOverLimit && vm.canArrange">
        <br />
        Your role lets you bring at most {{ vm.maxTopics }}. Remove topics or empty slots to get within it{{
          vm.isInPreparations ? ", or the qualifications can't start" : ""
        }}.
      </template>
    </Message>

    <!-- Add Topic -->
    <div v-if="vm.canEdit" class="flex flex-col gap-2">
      <div class="flex gap-2">
        <AutoComplete
          v-model="vm.searchQuery"
          :suggestions="vm.filteredTopics"
          optionLabel="title"
          placeholder="Search your topics…"
          aria-label="Search your topics"
          class="flex-1"
          :disabled="vm.isFull || vm.isBusy"
          dropdown
          forceSelection
          @complete="(e) => vm.searchTopics(e.query)"
          @option-select="(e) => onAddTopic(e.value)"
        >
          <template #empty>
            <div class="p-2 text-gray-500 dark:text-gray-400">
              {{
                vm.availableTopics.length === 0
                  ? "All your topics are already in this tournament"
                  : "No matching topics found"
              }}
            </div>
          </template>
        </AutoComplete>
        <Button
          v-if="vm.canArrange"
          label="Add empty slot"
          icon="pi pi-minus-circle"
          severity="secondary"
          outlined
          class="shrink-0"
          :disabled="vm.isFull || vm.isBusy"
          v-tooltip.bottom="'Reserve a priority position without a topic'"
          @click="onAddEmptySlot"
        />
      </div>
      <Message v-if="vm.isFull" severity="warn" variant="simple" size="small">
        Maximum reached ({{ vm.maxTopics }})
      </Message>
      <span v-if="vm.canArrange && vm.list.length > 1" class="text-xs text-gray-500 dark:text-gray-400">
        <span class="pointer-coarse:hidden">Drag rows by the handle</span>
        <span class="hidden pointer-coarse:inline">Use the arrows</span>
        to change the priority of the topics you bring.
      </span>
    </div>

    <TopicsTable
      :topics="vm.list"
      :loading="vm.isLoading"
      :disabled="vm.isSaving"
      :reorderable="vm.canArrange"
      :removable="vm.canArrange"
      showPosition
      dataKey="key"
      emptyMessage="You don't bring any topics to this tournament yet"
      @reorder="onReorder"
      @move="onMove"
      @remove="onRemoveRow"
    />
  </div>
</template>
