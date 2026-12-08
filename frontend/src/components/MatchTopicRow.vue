<script setup>
import { computed } from "vue";

const props = defineProps({
  // A match topic from the API
  topic: {
    type: Object,
    required: true,
  },
  // Whether the row is a list option the round can't pick
  unavailable: {
    type: Boolean,
    default: false,
  },
});

// The list picks the option a click reaches without checking that it can be picked, so a click on the co-author count
// or the unlocked mark of an unavailable option, which take the mouse for their tooltips, mustn't get there
const stopPickingUnavailable = (event) => {
  if (props.unavailable) event.stopPropagation();
};

const unlockedReason = computed(
  () => `${props.topic.ownerUsername}'s topics are unlocked, so they can't be played until they're locked again`,
);
</script>

<template>
  <span class="flex items-center gap-3 min-w-0">
    <span class="shrink-0 font-mono text-sm bg-gray-200 dark:bg-gray-600 px-2 py-0.5 rounded">
      #{{ topic.priorityIndex + 1 }}
    </span>
    <span class="truncate">{{ topic.topicTitle }}</span>
    <span
      class="shrink-0 text-xs px-2 py-0.5 rounded-full bg-blue-100 text-blue-800 dark:bg-blue-900 dark:text-blue-200"
    >
      {{ topic.ownerUsername }}
    </span>
    <!-- Takes the mouse through the field that shows the chosen topic and through an unavailable option (see the
         `match-topic-co-authors` rule in main.css), so its tooltip shows there too -->
    <span
      v-if="topic.coAuthorUsernames.length > 0"
      v-tooltip.top="{ value: topic.coAuthorUsernames.join('\n'), class: 'tooltip-lines' }"
      class="match-topic-co-authors shrink-0 pointer-events-auto cursor-default text-sm text-gray-500 dark:text-gray-400"
      :aria-label="`Co-authors: ${topic.coAuthorUsernames.join(', ')}`"
      @click="stopPickingUnavailable"
    >
      +{{ topic.coAuthorUsernames.length }}
    </span>
    <!-- Takes the mouse through an unavailable option, as the co-author count does, so its tooltip shows -->
    <span
      v-if="unavailable && topic.isOwnerUnlocked"
      v-tooltip.top="unlockedReason"
      class="match-topic-unlocked shrink-0 pointer-events-auto cursor-default text-amber-600 dark:text-amber-400"
      :aria-label="unlockedReason"
      @click="stopPickingUnavailable"
    >
      <i class="pi pi-lock-open" aria-hidden="true"></i>
    </span>
  </span>
</template>
