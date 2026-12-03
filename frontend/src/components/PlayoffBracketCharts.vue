<script setup>
import MatchSummary from "@/components/MatchSummary.vue";
import { playoffBracketChart } from "@/utils/bracket.js";
import OrganizationChart from "primevue/organizationchart";
import { computed } from "vue";

const props = defineProps({
  tournamentId: {
    type: String,
    required: true,
  },
  tournamentSize: {
    type: Number,
    required: true,
  },
  matches: {
    type: Array,
    required: true,
  },
});

const root = computed(() => playoffBracketChart(props.tournamentSize, props.matches));
</script>

<template>
  <div v-if="root" class="overflow-x-auto pb-2">
    <OrganizationChart :value="root">
      <template #default="{ node }">
        <MatchSummary
          v-if="node.data.match"
          :match="node.data.match"
          :title="node.data.title"
          :tournamentId="tournamentId"
          class="min-w-56"
        />

        <div v-else class="min-w-56 text-left">
          <div class="font-semibold text-gray-500 dark:text-gray-400 mb-2">{{ node.data.title }}</div>
          <ul class="flex flex-col gap-1 text-sm italic text-gray-500 dark:text-gray-400">
            <li v-for="(label, index) in node.data.slotLabels" :key="index">{{ label }}</li>
          </ul>
        </div>
      </template>
    </OrganizationChart>
  </div>
</template>
