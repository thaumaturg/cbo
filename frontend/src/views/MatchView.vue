<script setup>
import MatchRoundPanel from "@/components/MatchRoundPanel.vue";
import {
  matchTitle,
  outcomeLabel,
  outcomeTagClass,
  outcomeTagSeverity,
  playersByOutcome,
  reopenDeletionTitle,
} from "@/utils/match.js";
import { useNotify } from "@/utils/notify.js";
import { useUnsavedChangesGuard } from "@/utils/unsaved-changes.js";
import { useMatchViewModel } from "@/view-models/match/use-match-view-model.js";
import Accordion from "primevue/accordion";
import AccordionContent from "primevue/accordioncontent";
import AccordionHeader from "primevue/accordionheader";
import AccordionPanel from "primevue/accordionpanel";
import Button from "primevue/button";
import ConfirmDialog from "primevue/confirmdialog";
import Tag from "primevue/tag";
import { useConfirm } from "primevue/useconfirm";
import { computed, reactive, watch } from "vue";
import { RouterLink, useRoute } from "vue-router";

const REOPEN_CONFIRM_GROUP = "reopen-match";

const route = useRoute();
const notify = useNotify();
const confirm = useConfirm();

const tournamentId = computed(() => route.params.tournamentId);

const vm = reactive(
  useMatchViewModel({
    tournamentId: () => tournamentId.value,
    matchId: () => route.params.matchId,
  }),
);

useUnsavedChangesGuard(() => vm.hasUnsavedRounds);

// A failed load keeps the previous match, which mustn't be named or acted on while the route shows another one
const showsMatch = computed(() => !vm.isLoading && !vm.loadError);

const title = computed(() => (vm.match && !vm.loadError ? matchTitle(vm.match, vm.settledMatch) : "Match"));

const confirmHint = computed(() => {
  if (!vm.isFinished) return `Play all ${vm.roundsPerMatch} rounds before confirming.`;
  if (vm.hasUnsavedRounds) return "Save the changed rounds before confirming.";
  return "";
});

const matchRoute = (other) => ({
  name: "match-view",
  params: { tournamentId: tournamentId.value, matchId: other.id },
});

const roundsCountLabel = (count) => `${count} ${count === 1 ? "round" : "rounds"}`;

const loadMatch = async () => {
  const result = await vm.load();
  if (!result) return;

  const { unexpectedResult, tournamentResult, matchResult } = result;
  if (unexpectedResult) {
    notify.error("Load Failed", unexpectedResult.message);
  } else if (!tournamentResult.success) {
    notify.error("Tournament Load Failed", tournamentResult.message);
  } else if (!matchResult.success) {
    notify.error("Match Load Failed", matchResult.message);
  }
};

// After a change succeeds, the match reloads; each call of that reload that failed gets its own toast
const notifyRefreshFailures = (refreshFailures) => {
  for (const failure of refreshFailures) {
    notify.error("Match Load Failed", failure.message);
  }
};

const submitRound = async (roundIndex) => {
  const { numberInMatch } = vm.roundStates[roundIndex];
  const saved = await vm.saveRound(roundIndex);
  if (!saved) return;

  const { result, check, refreshFailures } = saved;
  if (check === "topic") {
    notify.warn("Topic Required", result.message);
  } else if (check === "answers") {
    notify.error("Validation Error", result.message);
  } else if (result.success) {
    notify.success("Round saved", `Round ${numberInMatch} was saved.`);
    notifyRefreshFailures(refreshFailures);
  } else {
    notify.error("Save Failed", result.message);
  }
};

const deleteRound = async (roundState) => {
  const { numberInMatch } = roundState;
  const { result, refreshFailures } = await vm.deleteRound(roundState);

  if (result.success) {
    notify.success("Round deleted", `Round ${numberInMatch} was deleted.`);
    notifyRefreshFailures(refreshFailures);
  } else {
    notify.error("Delete Failed", result.message);
  }
};

const handleDeleteRound = (roundIndex) => {
  if (!vm.canDeleteRound(roundIndex)) return;
  const roundState = vm.roundStates[roundIndex];

  confirm.require({
    message: `Are you sure you want to delete round ${roundState.numberInMatch}? Its answers are deleted and its topic can be played again. The round must be played again before the match can be confirmed.`,
    header: `Delete Round ${roundState.numberInMatch}`,
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Delete", severity: "danger" },
    accept: () => deleteRound(roundState),
  });
};

const handleConfirm = () => {
  confirm.require({
    message: `Are you sure you want to confirm ${title.value}? Its rounds will be locked, and the shootout or next matches its result calls for will be created. Reopen it to correct it later.`,
    header: `Confirm ${title.value}`,
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Confirm" },
    accept: async () => {
      const confirmedTitle = title.value;
      const { result, refreshFailures } = await vm.confirmMatch();

      if (result.success) {
        notify.success("Match confirmed", `${confirmedTitle} was confirmed.`);
        notifyRefreshFailures(refreshFailures);
      } else {
        notify.error("Confirm Failed", result.message);
      }
    },
  });
};

const reopen = async () => {
  const reopenedTitle = title.value;
  const { result, refreshFailures } = await vm.reopenMatch();

  if (result.success) {
    notify.success("Match reopened", `${reopenedTitle} can be edited again.`);
    notifyRefreshFailures(refreshFailures);
  } else {
    notify.error("Reopen Failed", result.message);
  }
};

const handleReopen = async () => {
  const deletionsResult = await vm.loadReopenDeletions();
  if (!deletionsResult.success) {
    notify.error("Reopen Failed", deletionsResult.message);
    return;
  }

  const deletesMatches = vm.reopenDeletions.length > 0;
  confirm.require({
    group: REOPEN_CONFIRM_GROUP,
    message: deletesMatches
      ? `Are you sure you want to reopen ${title.value}? These matches were created from its result and will be deleted with their rounds:`
      : `Are you sure you want to reopen ${title.value}? Its rounds can be edited again; no other match is deleted.`,
    header: `Reopen ${title.value}`,
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Reopen", severity: deletesMatches ? "danger" : undefined },
    accept: reopen,
  });
};

const backRoute = computed(() => ({
  name: "tournament-view",
  params: { tournamentId: tournamentId.value },
}));

// Links to a shootout or the match it settles stay on this page, so a new match id loads afresh. Leaving the page
// clears the id before the view unmounts, which mustn't load anything.
watch(
  () => route.params.matchId,
  (id) => {
    if (id) loadMatch();
  },
  { immediate: true },
);
</script>

<template>
  <main class="container mx-auto px-4 py-8 max-w-[95%]">
    <!-- Header -->
    <div class="mb-8">
      <div class="flex items-center gap-4 mb-2">
        <RouterLink :to="backRoute" custom v-slot="{ navigate }">
          <Button icon="pi pi-arrow-left" severity="secondary" text rounded @click="navigate" />
        </RouterLink>
        <h1 class="text-3xl font-bold text-gray-900 dark:text-gray-100">{{ title }}</h1>
        <span v-if="showsMatch && vm.match?.confirmedAt" class="text-sm text-gray-500 dark:text-gray-400">
          <i class="pi pi-lock mr-1"></i>Confirmed
        </span>
        <span v-else-if="showsMatch && vm.match?.isLocked" class="text-sm text-gray-500 dark:text-gray-400">
          <i class="pi pi-lock mr-1"></i>Locked
        </span>
        <!-- The span shows the tooltip, since a disabled button gets no mouse events -->
        <span
          v-if="showsMatch && vm.showConfirm"
          v-tooltip.top="{ value: confirmHint, disabled: vm.isReadyToConfirm }"
          class="inline-flex"
        >
          <Button
            label="Confirm"
            icon="pi pi-check"
            severity="success"
            :disabled="!vm.isReadyToConfirm || vm.isProcessing"
            @click="handleConfirm"
          />
        </span>
        <Button
          v-if="showsMatch && vm.showReopen"
          label="Reopen"
          icon="pi pi-lock-open"
          severity="secondary"
          outlined
          :disabled="vm.isProcessing"
          @click="handleReopen"
        />
      </div>
    </div>

    <!-- Loading State -->
    <div v-if="vm.isLoading" class="text-center py-16">
      <div class="text-gray-500 dark:text-gray-400">
        <i class="pi pi-spin pi-spinner text-5xl mb-4 block"></i>
        <p class="text-xl">Loading match data...</p>
      </div>
    </div>

    <!-- Error State -->
    <div v-else-if="vm.loadError" class="text-center py-16">
      <div class="text-gray-500 dark:text-gray-400">
        <i class="pi pi-exclamation-triangle text-5xl mb-4 block text-red-500"></i>
        <p class="text-xl mb-4">{{ vm.loadError }}</p>
        <RouterLink :to="backRoute" custom v-slot="{ navigate }">
          <Button label="Go Back" icon="pi pi-arrow-left" @click="navigate" />
        </RouterLink>
      </div>
    </div>

    <!-- Main Content -->
    <div v-else>
      <!-- Participants Info -->
      <div class="mb-6 p-4 bg-white dark:bg-gray-800 rounded-xl shadow-md">
        <h2 class="text-lg font-semibold mb-3 text-gray-900 dark:text-gray-100">
          <i class="pi pi-users mr-2 text-blue-500"></i>Participants
        </h2>
        <div class="flex flex-wrap gap-4">
          <div
            v-for="participant in vm.participants"
            :key="participant.id"
            class="px-4 py-2 bg-gray-100 dark:bg-gray-700 rounded-lg"
          >
            <span class="font-medium text-gray-800 dark:text-gray-200">{{ participant.username }}</span>
          </div>
        </div>
      </div>

      <!-- After confirming: the shootout it created, or the Outcomes of the match it decided -->
      <div
        v-if="vm.followUp && (vm.followUp.shootout || vm.followUp.decidedMatch)"
        class="mb-6 p-4 bg-white dark:bg-gray-800 rounded-xl shadow-md"
      >
        <h2 class="text-lg font-semibold mb-3 text-gray-900 dark:text-gray-100">
          <i class="pi pi-flag mr-2 text-green-500"></i>Outcome
        </h2>

        <p v-if="vm.followUp.shootout" class="mb-3 text-gray-700 dark:text-gray-300">
          The tied players play
          <RouterLink :to="matchRoute(vm.followUp.shootout)" class="font-medium text-blue-600 hover:underline">
            {{ matchTitle(vm.followUp.shootout, vm.followUp.settledMatch) }}
          </RouterLink>
        </p>

        <template v-if="vm.followUp.decidedMatch">
          <p v-if="vm.followUp.decidedMatch.id !== vm.match.id" class="mb-3 text-gray-700 dark:text-gray-300">
            This decided
            <RouterLink :to="matchRoute(vm.followUp.decidedMatch)" class="font-medium text-blue-600 hover:underline">
              {{ matchTitle(vm.followUp.decidedMatch) }}
            </RouterLink>
          </p>
          <ul class="flex flex-col gap-2">
            <li
              v-for="player in playersByOutcome(vm.followUp.decidedMatch)"
              :key="player.id"
              class="flex items-center gap-3"
            >
              <Tag
                :value="outcomeLabel(player)"
                :severity="outcomeTagSeverity(player)"
                :class="outcomeTagClass(player)"
                class="text-xs min-w-24"
              />
              <span class="font-medium text-gray-800 dark:text-gray-200">{{ player.username }}</span>
            </li>
          </ul>
        </template>
      </div>

      <!-- No Rounds Message -->
      <div
        v-if="vm.roundStates.length === 0 && !vm.canEdit"
        class="text-center py-16 bg-white dark:bg-gray-800 rounded-xl shadow-md"
      >
        <i class="pi pi-info-circle text-5xl mb-4 block text-gray-400"></i>
        <p class="text-xl text-gray-500 dark:text-gray-400">No rounds have been played yet</p>
      </div>

      <!-- Rounds Accordion -->
      <Accordion v-if="vm.roundStates.length > 0" :multiple="true" v-model:value="vm.expandedPanels">
        <AccordionPanel
          v-for="(roundState, index) in vm.roundStates"
          :key="roundState.numberInMatch"
          :value="String(roundState.numberInMatch)"
        >
          <AccordionHeader>
            <div class="flex items-center gap-3 w-full">
              <span class="font-semibold">Round {{ roundState.numberInMatch }}</span>
              <span v-if="vm.canEdit && roundState.hasChanges" class="text-sm text-amber-600 dark:text-amber-400">
                <i class="pi pi-exclamation-circle mr-1"></i>Unsaved changes
              </span>
            </div>
          </AccordionHeader>
          <AccordionContent :pt="{ contentWrapper: { class: 'min-w-0' } }">
            <div
              v-if="vm.canEdit && vm.waitsForEarlierRound(roundState)"
              class="m-4 text-center py-8 text-gray-500 dark:text-gray-400 bg-gray-50 dark:bg-gray-900 rounded-lg"
            >
              <i class="pi pi-lock text-3xl mb-2 block"></i>
              <p>Play round {{ vm.nextRoundNumber }} first</p>
            </div>
            <MatchRoundPanel
              v-else
              :roundState="roundState"
              :roundIndex="index"
              :participants="vm.participants"
              :topics="vm.topics"
              :topicsLoadFailed="vm.topicsLoadFailed"
              :topicPickerSettings="vm.topicPickerSettings[roundState.numberInMatch]"
              @update:topicPickerSettings="(settings) => (vm.topicPickerSettings[roundState.numberInMatch] = settings)"
              :allRoundStates="vm.roundStates"
              :matchRounds="vm.match?.rounds || []"
              :tournamentId="tournamentId"
              :canEdit="vm.canEdit"
              :isProcessing="vm.isProcessing"
              @update:roundState="(state) => vm.updateRoundState(index, state)"
              @submit="submitRound"
              @delete="handleDeleteRound"
            />
          </AccordionContent>
        </AccordionPanel>
      </Accordion>
    </div>

    <!-- Reopen confirmation, listing the matches it deletes -->
    <ConfirmDialog :group="REOPEN_CONFIRM_GROUP">
      <template #message="{ message }">
        <div class="flex flex-col gap-3">
          <p>{{ message.message }}</p>
          <ul v-if="vm.reopenDeletions.length > 0" class="list-disc pl-6 text-sm">
            <li v-for="deletion in vm.reopenDeletions" :key="deletion.matchId">
              {{ reopenDeletionTitle(deletion) }}: {{ roundsCountLabel(deletion.roundsCount) }}
            </li>
          </ul>
        </div>
      </template>
    </ConfirmDialog>
  </main>
</template>

<style scoped></style>
