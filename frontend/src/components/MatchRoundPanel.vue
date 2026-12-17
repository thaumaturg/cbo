<script setup>
import LinkifiedText from "@/components/LinkifiedText.vue";
import MatchTopicPicker from "@/components/MatchTopicPicker.vue";
import { LIMITS } from "@/domain/limits.js";
import { useAuthStore } from "@/stores/auth.js";
import { useNotify } from "@/utils/notify.js";
import { tournamentTopicRoute } from "@/utils/tournament.js";
import { useMatchRoundViewModel } from "@/view-models/match-round/use-match-round-view-model.js";
import Button from "primevue/button";
import Column from "primevue/column";
import DataTable from "primevue/datatable";
import InputNumber from "primevue/inputnumber";
import RadioButton from "primevue/radiobutton";
import Skeleton from "primevue/skeleton";
import ToggleSwitch from "primevue/toggleswitch";
import { useConfirm } from "primevue/useconfirm";
import { computed, onMounted, reactive, ref } from "vue";
import { RouterLink, useRoute } from "vue-router";

const props = defineProps({
  roundState: {
    type: Object,
    required: true,
  },
  roundIndex: {
    type: Number,
    required: true,
  },
  participants: {
    type: Array,
    required: true,
  },
  // Every topic of the tournament; empty unless the round can be edited
  topics: {
    type: Array,
    required: true,
  },
  // Whether the topics failed to load, which leaves them empty
  topicsLoadFailed: {
    type: Boolean,
    default: false,
  },
  // The round's topic picker settings, kept by the match page
  topicPickerSettings: {
    type: Object,
    required: true,
  },
  allRoundStates: {
    type: Array,
    required: true,
  },
  matchRounds: {
    type: Array,
    default: () => [],
  },
  tournamentId: {
    type: String,
    required: true,
  },
  canEdit: {
    type: Boolean,
    default: false,
  },
  isProcessing: {
    type: Boolean,
    default: false,
  },
});

const emit = defineEmits(["submit", "delete", "update:roundState", "update:topicPickerSettings"]);

const notify = useNotify();
const confirm = useConfirm();
const route = useRoute();
const authStore = useAuthStore();

const vm = reactive(
  useMatchRoundViewModel({
    roundState: () => props.roundState,
    roundIndex: () => props.roundIndex,
    allRoundStates: () => props.allRoundStates,
    topics: () => props.topics,
    matchRounds: () => props.matchRounds,
    tournamentId: () => props.tournamentId,
    canEdit: () => props.canEdit,
    updateRoundState: (state) => emit("update:roundState", state),
  }),
);

onMounted(() => vm.loadTopicDetails());

// The topic page of the round's topic, whose Back returns to this match
const selectedTopicRoute = computed(() =>
  tournamentTopicRoute(
    {
      tournamentId: props.tournamentId,
      topicId: props.roundState.selectedTopicId,
      ownerUsername: vm.selectedTopicOwnerUsername,
    },
    authStore.userName,
    { matchId: route.params.matchId },
  ),
);

const setAnswerValue = (questionId, participantId, value) => {
  const refusal = vm.setAnswerValue(questionId, participantId, value);
  if (refusal) {
    notify.warn("Invalid Selection", refusal);
  }
};

// Remounts the topic picker and mode switch, which keep a declined value shown although the round never took it
const controlsKey = ref(0);

// Changing what the answers are about clears them, so entered answers are only dropped once the user agrees
const confirmClearingAnswers = (change, apply) => {
  if (!vm.hasEnteredAnswers) {
    apply();
    return;
  }

  confirm.require({
    header: "Clear Answers?",
    message: `Changing the ${change} clears the answers entered for round ${props.roundState.numberInMatch}.`,
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Clear Answers", severity: "danger" },
    accept: apply,
    reject: () => controlsKey.value++,
    // Closing the dialog with Escape or its close button declines too
    onHide: () => controlsKey.value++,
  });
};

const toggleOverrideMode = (newValue) => {
  if (!props.canEdit) return;

  confirmClearingAnswers("scoring mode", () => vm.setOverrideMode(newValue));
};

const onTopicChange = (topicId) => {
  if (!props.canEdit) return;

  confirmClearingAnswers("topic", async () => {
    const result = await vm.selectTopic(topicId);
    if (result && !result.success) {
      notify.error("Topic Load Failed", result.message);
    }
  });
};

const handleSubmit = () => {
  emit("submit", props.roundIndex);
};

const handleDelete = () => {
  emit("delete", props.roundIndex);
};
</script>

<template>
  <div class="p-4 space-y-6">
    <!-- Topic Selection (Creator) or Topic Display (read-only) -->
    <div class="flex flex-col gap-2">
      <!-- Topic Selector (only for Creator) -->
      <div v-if="canEdit" class="flex items-center gap-3">
        <MatchTopicPicker
          :key="`topic-${controlsKey}`"
          :modelValue="roundState.selectedTopicId"
          @update:modelValue="onTopicChange"
          :topics="topics"
          :loadFailed="topicsLoadFailed"
          :takenTopicIds="vm.takenTopicIds"
          :settings="topicPickerSettings"
          @update:settings="(settings) => emit('update:topicPickerSettings', settings)"
          :showClear="!roundState.existingRoundId"
          class="flex-1 min-w-0"
        />
        <!-- A new tab, so unsaved changes to the round aren't lost -->
        <RouterLink
          v-if="roundState.selectedTopicId"
          :to="selectedTopicRoute"
          target="_blank"
          class="text-blue-600 hover:text-blue-800 dark:text-blue-400"
          aria-label="Open the topic page in a new tab"
          v-tooltip.top="'Open the topic page in a new tab'"
        >
          <i class="pi pi-external-link" aria-hidden="true"></i>
        </RouterLink>
      </div>

      <!-- Topic Display (read-only for non-creators) -->
      <div v-else-if="roundState.selectedTopicId">
        <label class="font-semibold text-gray-700 dark:text-gray-300">Topic</label>
        <p class="text-gray-800 dark:text-gray-200">
          <RouterLink :to="selectedTopicRoute" class="font-semibold hover:underline">
            {{ vm.selectedTopicTitle || `Topic ID: ${roundState.selectedTopicId}` }}
          </RouterLink>
        </p>
      </div>
    </div>

    <!-- Topic Details Section (shared for both modes) -->
    <template v-if="roundState.selectedTopicId">
      <!-- Loading skeleton for topic details and table -->
      <template v-if="vm.isLoadingTopicDetails">
        <!-- Authors/Description skeleton -->
        <div class="p-4 bg-white dark:bg-gray-800 rounded-xl shadow-md">
          <div class="flex items-center gap-2 mb-3">
            <Skeleton width="1.5rem" height="1.5rem" shape="circle" />
            <Skeleton width="6rem" height="1.5rem" />
          </div>
          <div class="flex flex-wrap gap-4">
            <Skeleton width="5rem" height="2.25rem" borderRadius="0.5rem" />
            <Skeleton width="6rem" height="2.25rem" borderRadius="0.5rem" />
          </div>
        </div>

        <!-- Override toggle skeleton -->
        <div
          class="flex items-center gap-3 p-3 bg-gray-100 dark:bg-gray-800 rounded-lg border border-gray-200 dark:border-gray-700"
        >
          <Skeleton width="2.5rem" height="1.5rem" borderRadius="1rem" />
          <Skeleton width="10rem" height="1rem" />
        </div>

        <!-- Table skeleton -->
        <div class="bg-white dark:bg-gray-800 rounded-xl shadow-md overflow-hidden">
          <!-- Table header skeleton -->
          <div class="flex gap-4 p-3 bg-gray-50 dark:bg-gray-700 border-b border-gray-200 dark:border-gray-600">
            <Skeleton width="4rem" height="1rem" />
            <Skeleton width="4rem" height="1rem" />
            <Skeleton width="12rem" height="1rem" />
            <Skeleton width="8rem" height="1rem" />
            <Skeleton width="6rem" height="1rem" />
          </div>
          <!-- Table rows skeleton -->
          <div v-for="i in 5" :key="i" class="flex gap-4 p-3 border-b border-gray-100 dark:border-gray-700">
            <Skeleton width="3rem" height="1.25rem" />
            <Skeleton width="3rem" height="1.25rem" />
            <Skeleton width="100%" height="1.25rem" />
            <Skeleton width="6rem" height="1.25rem" />
            <Skeleton width="4rem" height="1.25rem" />
          </div>
        </div>
      </template>

      <!-- Authors display -->
      <transition name="fade">
        <div
          v-if="!vm.isLoadingTopicDetails && vm.actualAuthors.length > 0"
          class="p-4 bg-white dark:bg-gray-800 rounded-xl shadow-md"
        >
          <h3 class="text-lg font-semibold mb-3 text-gray-900 dark:text-gray-100">
            <i class="pi pi-users mr-2 text-blue-500"></i>Authors
          </h3>
          <div class="flex flex-wrap gap-4">
            <div
              v-for="author in vm.actualAuthors"
              :key="author.id"
              class="px-4 py-2 bg-gray-100 dark:bg-gray-700 rounded-lg"
            >
              <span class="font-medium text-gray-800 dark:text-gray-200">{{ author.username }}</span>
            </div>
          </div>
        </div>
      </transition>

      <!-- Topic Description -->
      <transition name="fade">
        <div
          v-if="!vm.isLoadingTopicDetails && vm.topicDescription"
          class="p-4 bg-white dark:bg-gray-800 rounded-xl shadow-md"
        >
          <h3 class="text-lg font-semibold mb-3 text-gray-900 dark:text-gray-100">
            <i class="pi pi-align-left mr-2 text-purple-500"></i>Description
          </h3>
          <LinkifiedText :text="vm.topicDescription" class="block text-gray-700 dark:text-gray-300" />
        </div>
      </transition>

      <!-- Override Mode Toggle -->
      <div
        v-if="!vm.isLoadingTopicDetails"
        class="flex items-center gap-3 p-3 bg-gray-100 dark:bg-gray-800 rounded-lg border border-gray-200 dark:border-gray-700"
      >
        <ToggleSwitch
          :key="`mode-${controlsKey}`"
          :modelValue="vm.localIsOverrideMode"
          @update:modelValue="toggleOverrideMode"
          :disabled="!canEdit"
        />
        <span class="font-medium text-gray-700 dark:text-gray-300">Override Costs Mode</span>
      </div>
    </template>

    <!-- Questions Table (shown when topic is selected and details are loaded) -->
    <div v-if="roundState.selectedTopicId && !vm.isLoadingTopicDetails && vm.localQuestions.length > 0">
      <DataTable
        :value="vm.localQuestions"
        dataKey="id"
        stripedRows
        size="small"
        scrollable
        scrollHeight="calc(100dvh - 8rem)"
      >
        <Column field="cost" header="Cost" style="width: 80px" class="text-center">
          <template #body="{ data }">
            <span class="font-medium text-gray-700 dark:text-gray-300">{{ data.cost }}</span>
          </template>
        </Column>

        <Column field="text" header="Question" style="min-width: 250px">
          <template #body="{ data }">
            <LinkifiedText :text="data.text" class="block text-gray-800 dark:text-gray-200" />
          </template>
        </Column>

        <Column field="answer" header="Answer" style="min-width: 150px">
          <template #body="{ data }">
            <LinkifiedText :text="data.answer" class="block text-gray-600 dark:text-gray-400 italic" />
          </template>
        </Column>

        <Column field="comment" header="Comment" style="min-width: 120px">
          <template #body="{ data }">
            <LinkifiedText
              v-if="data.comment"
              :text="data.comment"
              class="block text-gray-500 dark:text-gray-500 text-sm"
            />
            <div v-else class="text-gray-400">-</div>
          </template>
        </Column>

        <!-- Dynamic columns for each participant -->
        <Column v-for="participant in participants" :key="participant.id" style="min-width: 140px">
          <template #header>
            <div class="w-full text-center">{{ participant.username }}</div>
          </template>
          <template #body="{ data }">
            <!-- Override Mode: Input field for custom score -->
            <div v-if="vm.localIsOverrideMode" class="flex justify-center">
              <InputNumber
                :modelValue="vm.getOverrideCostValue(data.id, participant.id)"
                @update:modelValue="(val) => vm.setOverrideCostValue(data.id, participant.id, val)"
                :disabled="!canEdit"
                :min="LIMITS.rounds.overrideCostMin"
                :max="LIMITS.rounds.overrideCostMax"
                inputClass="w-16 text-center"
                class="p-inputnumber-sm"
                placeholder="0"
              />
            </div>
            <!-- Standard Mode: Radio buttons for correct/incorrect -->
            <div v-else class="flex justify-center gap-3">
              <div
                :class="['flex items-center gap-1', canEdit ? 'cursor-pointer' : 'opacity-75']"
                @click="canEdit && setAnswerValue(data.id, participant.id, true)"
              >
                <RadioButton
                  :modelValue="vm.getAnswerValue(data.id, participant.id)"
                  :value="true"
                  :pt="{ input: { class: 'pointer-events-none' } }"
                  :disabled="!canEdit"
                />
                <span class="text-green-600 dark:text-green-400 text-xs">
                  <i class="pi pi-check"></i>
                </span>
              </div>
              <div
                :class="['flex items-center gap-1', canEdit ? 'cursor-pointer' : 'opacity-75']"
                @click="canEdit && setAnswerValue(data.id, participant.id, false)"
              >
                <RadioButton
                  :modelValue="vm.getAnswerValue(data.id, participant.id)"
                  :value="false"
                  :pt="{ input: { class: 'pointer-events-none' } }"
                  :disabled="!canEdit"
                />
                <span class="text-red-600 dark:text-red-400 text-xs">
                  <i class="pi pi-times"></i>
                </span>
              </div>
            </div>
          </template>
        </Column>
      </DataTable>
    </div>

    <!-- No topic selected message -->
    <div
      v-else-if="!roundState.selectedTopicId"
      class="text-center py-8 text-gray-500 dark:text-gray-400 bg-gray-50 dark:bg-gray-900 rounded-lg"
    >
      <i class="pi pi-info-circle text-3xl mb-2 block"></i>
      <p v-if="canEdit">Select a topic to view questions and record answers</p>
      <p v-else>No round played yet</p>
    </div>

    <!-- No questions available -->
    <div
      v-else-if="!vm.isLoadingTopicDetails && vm.localQuestions.length === 0"
      class="text-center py-8 text-gray-500 dark:text-gray-400 bg-gray-50 dark:bg-gray-900 rounded-lg"
    >
      <i class="pi pi-exclamation-circle text-3xl mb-2 block"></i>
      <p>No questions found for this topic</p>
    </div>

    <!-- Action Buttons (Creator only). Outside the questions table, so a saved round whose topic has no questions or
         failed to load can still be deleted. -->
    <div
      v-if="
        canEdit &&
        roundState.selectedTopicId &&
        !vm.isLoadingTopicDetails &&
        (roundState.existingRoundId || vm.localQuestions.length > 0)
      "
      class="flex justify-end gap-2"
    >
      <Button
        v-if="roundState.existingRoundId"
        label="Delete Round"
        icon="pi pi-trash"
        severity="danger"
        text
        :disabled="isProcessing"
        @click="handleDelete"
      />
      <Button
        v-if="vm.localQuestions.length > 0"
        label="Save Round"
        icon="pi pi-save"
        :loading="isProcessing"
        :disabled="isProcessing || !roundState.hasChanges"
        @click="handleSubmit"
      />
    </div>
  </div>
</template>

<style scoped></style>
