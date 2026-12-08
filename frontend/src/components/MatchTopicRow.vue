<script setup>
defineProps({
  // A match topic from the API
  topic: {
    type: Object,
    required: true,
  },
});
</script>

<template>
  <span class="flex items-center gap-3 min-w-0">
    <span class="shrink-0 font-mono text-sm bg-gray-200 dark:bg-gray-600 px-2 py-0.5 rounded">
      #{{ topic.priorityIndex + 1 }}
    </span>
    <span class="truncate">{{ topic.topicTitle }}</span>
    <span class="shrink-0 text-xs px-2 py-0.5 rounded-full bg-blue-100 text-blue-800 dark:bg-blue-900 dark:text-blue-200">
      {{ topic.ownerUsername }}
    </span>
    <!-- Clickable through the field that shows the chosen topic, so its tooltip shows there too -->
    <span
      v-if="topic.coAuthorUsernames.length > 0"
      v-tooltip.top="{ value: topic.coAuthorUsernames.join('\n'), class: 'tooltip-lines' }"
      class="shrink-0 pointer-events-auto cursor-default text-sm text-gray-500 dark:text-gray-400"
      :aria-label="`Co-authors: ${topic.coAuthorUsernames.join(', ')}`"
    >
      +{{ topic.coAuthorUsernames.length }}
    </span>
  </span>
</template>
