<script setup>
import { splitLinks } from "@/utils/linkify.js";
import { computed } from "vue";

const props = defineProps({
  text: {
    type: String,
    default: "",
  },
});

const parts = computed(() => splitLinks(props.text));
</script>

<!-- Links open in a new tab so leaving the page can't lose unsaved work, such as a round's answers. -->
<template>
  <span class="whitespace-pre-wrap break-words">
    <template v-for="(part, index) in parts" :key="index">
      <a
        v-if="part.href"
        :href="part.href"
        target="_blank"
        rel="noopener noreferrer"
        class="text-blue-600 dark:text-blue-400 underline break-all"
        @click.stop
        >{{ part.text }}</a
      >
      <template v-else>{{ part.text }}</template>
    </template>
  </span>
</template>
