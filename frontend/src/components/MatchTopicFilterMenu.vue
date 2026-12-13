<script setup>
import { isDefaultTopicFilter, topicFilterOptions } from "@/utils/match-topics.js";
import Button from "primevue/button";
import Checkbox from "primevue/checkbox";
import Popover from "primevue/popover";
import ToggleSwitch from "primevue/toggleswitch";
import { computed, ref, useId } from "vue";

const props = defineProps({
  // Every topic of the tournament, which the boxes are taken from
  topics: {
    type: Array,
    required: true,
  },
  // Each owner's topics left, shown next to their name (see `topicsLeftByOwner`)
  topicsLeft: {
    type: Map,
    required: true,
  },
  // Priority indexes whose box is unticked
  hiddenPriorities: {
    type: Array,
    required: true,
  },
  // Owners' usernames whose box is unticked
  hiddenOwners: {
    type: Array,
    required: true,
  },
  // Whether topics this round can't pick are listed, greyed out
  showUnavailable: {
    type: Boolean,
    required: true,
  },
});

const emit = defineEmits(["update:hiddenPriorities", "update:hiddenOwners", "update:showUnavailable"]);

// Several rounds' menus can be on the page at once, so their inputs need ids of their own
const id = useId();

const columns = computed(() => {
  const { priorityIndexes, owners } = topicFilterOptions(props.topics);
  return [
    {
      key: "priorities",
      title: "Priority",
      allName: "priorities",
      values: priorityIndexes,
      hidden: props.hiddenPriorities,
      label: (priorityIndex) => `#${priorityIndex + 1}`,
      labelClass: "font-mono",
      detail: null,
      event: "update:hiddenPriorities",
    },
    {
      key: "owners",
      title: "Owner",
      allName: "owners",
      values: owners,
      hidden: props.hiddenOwners,
      label: (owner) => owner,
      labelClass: "",
      detail: (owner) => `${props.topicsLeft.get(owner) ?? 0} left`,
      event: "update:hiddenOwners",
    },
  ].map((column) => ({ ...column, allTicked: column.values.every((value) => !column.hidden.includes(value)) }));
});

const setTicked = (column, value, ticked) =>
  emit(column.event, ticked ? column.hidden.filter((hidden) => hidden !== value) : [...column.hidden, value]);

const toggleAll = (column) => emit(column.event, column.allTicked ? [...column.values] : []);

const popover = ref(null);
const isOpen = ref(false);

const isDefault = computed(() => isDefaultTopicFilter(props));
</script>

<template>
  <Button
    type="button"
    icon="pi pi-filter"
    :severity="isDefault ? 'secondary' : undefined"
    :outlined="isDefault"
    aria-label="Filter topics"
    aria-haspopup="true"
    :aria-expanded="isOpen"
    v-tooltip.top="'Filter topics'"
    @click="(event) => popover.toggle(event)"
  />
  <Popover ref="popover" @show="isOpen = true" @hide="isOpen = false">
    <div class="flex flex-col gap-3">
      <div class="grid grid-cols-2 gap-6">
        <div
          v-for="column in columns"
          :key="column.key"
          role="group"
          :aria-labelledby="`${id}-${column.key}`"
          class="flex flex-col gap-2 min-w-0"
        >
          <div class="flex items-center justify-between gap-3">
            <span :id="`${id}-${column.key}`" class="font-semibold text-gray-700 dark:text-gray-300">
              {{ column.title }}
            </span>
            <Button
              type="button"
              :label="column.allTicked ? 'Deselect all' : 'Select all'"
              :aria-label="`${column.allTicked ? 'Deselect' : 'Select'} all ${column.allName}`"
              text
              size="small"
              @click="toggleAll(column)"
            />
          </div>
          <div class="flex flex-col gap-2 max-h-60 overflow-y-auto">
            <div v-for="(value, index) in column.values" :key="value" class="flex items-center gap-2 min-w-0">
              <Checkbox
                :inputId="`${id}-${column.key}-${index}`"
                :modelValue="!column.hidden.includes(value)"
                binary
                size="small"
                @update:modelValue="(ticked) => setTicked(column, value, ticked)"
              />
              <!-- The detail stays whole while a long label is truncated; pre keeps the space before its dot -->
              <label
                :for="`${id}-${column.key}-${index}`"
                class="flex min-w-0 cursor-pointer text-sm text-gray-700 dark:text-gray-300"
              >
                <span :class="['truncate', column.labelClass]">{{ column.label(value) }}</span>
                <span v-if="column.detail" class="shrink-0 whitespace-pre text-gray-500 dark:text-gray-400">
                  · {{ column.detail(value) }}</span
                >
              </label>
            </div>
          </div>
        </div>
      </div>
      <div class="flex items-center gap-3 pt-3 border-t border-gray-200 dark:border-gray-700">
        <ToggleSwitch
          :inputId="`${id}-unavailable`"
          :modelValue="showUnavailable"
          @update:modelValue="(show) => emit('update:showUnavailable', show)"
        />
        <label :for="`${id}-unavailable`" class="cursor-pointer text-gray-700 dark:text-gray-300">
          Show unavailable
        </label>
      </div>
    </div>
  </Popover>
</template>
