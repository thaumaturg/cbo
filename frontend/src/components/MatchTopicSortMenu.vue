<script setup>
import { isDefaultTopicSort } from "@/utils/match-topics.js";
import Button from "primevue/button";
import Popover from "primevue/popover";
import SelectButton from "primevue/selectbutton";
import { computed, ref } from "vue";

const props = defineProps({
  // "priority", "owner" or "topicsLeft": what the topics are sorted by first
  sortKey: {
    type: String,
    required: true,
  },
  // "asc" or "desc": the order of owners' usernames
  sortDirection: {
    type: String,
    required: true,
  },
});

const emit = defineEmits(["update:sortKey", "update:sortDirection"]);

const directionOptions = [
  { label: "A–Z", value: "asc" },
  { label: "Z–A", value: "desc" },
];

const keyOptions = [
  { label: "By priority", value: "priority" },
  { label: "By owner", value: "owner" },
  { label: "By topics left", value: "topicsLeft" },
];

const popover = ref(null);
const isOpen = ref(false);

const isDefault = computed(() => isDefaultTopicSort(props));
</script>

<template>
  <Button
    type="button"
    icon="pi pi-sort-alt"
    :severity="isDefault ? 'secondary' : undefined"
    :outlined="isDefault"
    aria-label="Sort topics"
    aria-haspopup="true"
    :aria-expanded="isOpen"
    v-tooltip.top="'Sort topics'"
    @click="(event) => popover.toggle(event)"
  />
  <Popover ref="popover" @show="isOpen = true" @hide="isOpen = false">
    <div class="flex flex-col gap-3 whitespace-nowrap">
      <SelectButton
        :modelValue="sortDirection"
        @update:modelValue="(direction) => emit('update:sortDirection', direction)"
        :options="directionOptions"
        optionLabel="label"
        optionValue="value"
        :allowEmpty="false"
        size="small"
        fluid
        aria-label="Owner order"
      />
      <SelectButton
        :modelValue="sortKey"
        @update:modelValue="(key) => emit('update:sortKey', key)"
        :options="keyOptions"
        optionLabel="label"
        optionValue="value"
        :allowEmpty="false"
        size="small"
        fluid
        aria-label="Sort by"
      />
    </div>
  </Popover>
</template>
