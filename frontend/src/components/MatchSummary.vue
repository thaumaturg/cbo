<script setup>
import { LIMITS } from "@/domain/limits.js";
import { isQualificationMatch, outcomeLabel, outcomeTagClass, outcomeTagSeverity } from "@/utils/match.js";
import Tag from "primevue/tag";
import { computed } from "vue";
import { RouterLink } from "vue-router";

const props = defineProps({
  match: {
    type: Object,
    required: true,
  },
  tournamentId: {
    type: String,
    required: true,
  },
  title: {
    type: String,
    required: true,
  },
});

// Only qualification matches get points; the other kinds show each player's outcome instead
const showsPoints = computed(() => isQualificationMatch(props.match));

const roundsLabel = computed(
  () => `${props.match.roundsCount ?? 0} / ${LIMITS.matches.roundsPerMatch[props.match.type]} rounds`,
);

const matchRoute = computed(() => ({
  name: "match-view",
  params: {
    tournamentId: props.tournamentId,
    matchId: props.match.id,
  },
}));
</script>

<template>
  <RouterLink :to="matchRoute" class="block text-left">
    <div class="flex items-center justify-between gap-3 mb-2">
      <span class="font-semibold text-gray-900 dark:text-gray-100">
        <i v-if="match.confirmedAt" v-tooltip.top="'Confirmed'" class="pi pi-check-circle text-xs mr-1"></i>
        {{ title }}
      </span>
      <span class="text-xs text-gray-500 dark:text-gray-400">{{ roundsLabel }}</span>
    </div>

    <div class="grid grid-cols-[1fr_auto_auto] items-center gap-x-3 gap-y-1 text-sm">
      <span class="text-xs text-gray-500 dark:text-gray-400">Player</span>
      <span v-if="showsPoints" class="text-xs text-right text-gray-500 dark:text-gray-400">Points</span>
      <span class="text-xs text-right text-gray-500 dark:text-gray-400">Score</span>
      <span v-if="!showsPoints"></span>

      <template v-for="player in match.matchParticipants" :key="player.id">
        <div class="flex flex-col">
          <span class="font-medium text-gray-800 dark:text-gray-200">{{ player.username }}</span>
          <span v-if="player.sourceLabel" class="text-xs text-gray-500 dark:text-gray-400">
            {{ player.sourceLabel }}
          </span>
        </div>
        <span v-if="showsPoints" class="text-right text-gray-600 dark:text-gray-400">{{
          player.pointsSum ?? "-"
        }}</span>
        <span class="text-right text-gray-600 dark:text-gray-400">{{ player.scoreSum ?? "-" }}</span>
        <span v-if="!showsPoints">
          <Tag
            v-if="outcomeLabel(player)"
            :value="outcomeLabel(player)"
            :severity="outcomeTagSeverity(player)"
            :class="outcomeTagClass(player)"
            class="text-xs"
          />
        </span>
      </template>
    </div>
  </RouterLink>
</template>
