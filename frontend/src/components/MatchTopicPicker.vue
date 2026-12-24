<script setup>
import MatchTopicFilterMenu from "@/components/MatchTopicFilterMenu.vue";
import MatchTopicRow from "@/components/MatchTopicRow.vue";
import MatchTopicSortMenu from "@/components/MatchTopicSortMenu.vue";
import { matchesTopicFilters, matchesTopicSearch, sortTopics, topicsLeftByOwner } from "@/utils/match-topics.js";
import AutoComplete from "primevue/autocomplete";
import { computed, nextTick, ref } from "vue";

const props = defineProps({
  // The chosen topic's id, or null
  modelValue: {
    type: String,
    default: null,
  },
  // Every topic of the tournament, as the match topics endpoint returns them
  topics: {
    type: Array,
    required: true,
  },
  // Whether the topics failed to load, which leaves them empty
  loadFailed: {
    type: Boolean,
    default: false,
  },
  // Topics chosen by the match's other rounds, saved or not, which this round can't pick
  takenTopicIds: {
    type: Array,
    default: () => [],
  },
  // The round's sort and filter settings (see `defaultTopicPickerSettings`)
  settings: {
    type: Object,
    required: true,
  },
  showClear: {
    type: Boolean,
    default: false,
  },
});

const emit = defineEmits(["update:modelValue", "update:settings"]);

// AutoComplete holds the typed search, or briefly the topic object as it's picked
const boxValue = ref("");
const autoComplete = ref(null);
const searchResults = ref([]);

const isSearching = computed(() => typeof boxValue.value === "string" && boxValue.value !== "");

const chosenTopic = computed(() => props.topics.find((topic) => topic.topicId === props.modelValue) ?? null);
const canClear = computed(() => props.showClear && !!chosenTopic.value);

const isUnavailable = (topic) => !topic.isAvailable || props.takenTopicIds.includes(topic.topicId);

// The other rounds' choices and this round's own, so picking a topic counts it straight away
const topicsLeft = computed(() =>
  topicsLeftByOwner(props.topics, props.modelValue ? [...props.takenTopicIds, props.modelValue] : props.takenTopicIds),
);

const shownTopics = computed(() =>
  props.topics.filter((topic) => props.settings.showUnavailable || !isUnavailable(topic)),
);

const listedTopics = computed(() =>
  sortTopics(
    shownTopics.value.filter((topic) => matchesTopicFilters(topic, props.settings)),
    props.settings,
    topicsLeft.value,
  ),
);

const updateSettings = (changes) => emit("update:settings", { ...props.settings, ...changes });

const emptyMessage = computed(() => {
  if (props.loadFailed) return "Couldn't load topics. Reload the page to try again.";
  if (shownTopics.value.length === 0) return "No available topics";
  if (listedTopics.value.length === 0) return "No topics match the filters";
  return "No topics match the search";
});

const search = (event) => {
  searchResults.value = listedTopics.value.filter((topic) => matchesTopicSearch(topic, event.query));
};

// AutoComplete opens its list only on typing or its dropdown button. Its `completeOnFocus` misses a click on the input
// when it's already focused, as it is after a pick
const openList = () => {
  search({ query: isSearching.value ? boxValue.value : "" });
  autoComplete.value.show();
};

// The field shows the chosen topic again, rather than the search or the picked topic's title
const clearSearch = () => {
  boxValue.value = "";
};

// AutoComplete keeps the picked topic as its own value until ours changes, so clearing in the same tick as the pick,
// when the search was already empty, leaves its title typed in the field under the chosen topic's row
const pickTopic = (event) => {
  nextTick(clearSearch);
  if (event.value.topicId !== props.modelValue) emit("update:modelValue", event.value.topicId);
};
</script>

<template>
  <div class="flex items-center gap-2">
    <div class="relative flex-1 min-w-0">
      <AutoComplete
        ref="autoComplete"
        v-model="boxValue"
        :suggestions="searchResults"
        optionLabel="topicTitle"
        :optionDisabled="isUnavailable"
        :placeholder="chosenTopic ? '' : 'Search topics…'"
        :ariaLabel="
          chosenTopic
            ? `Search topics, chosen: #${chosenTopic.priorityIndex + 1} ${chosenTopic.topicTitle}`
            : 'Search topics'
        "
        fluid
        dropdown
        :inputStyle="canClear ? { paddingInlineEnd: '2.25rem' } : undefined"
        :inputProps="{ onClick: openList }"
        @complete="search"
        @option-select="pickTopic"
        @hide="clearSearch"
      >
        <template #option="{ option }">
          <MatchTopicRow :topic="option" :unavailable="isUnavailable(option)" />
        </template>
        <template #empty>
          <div class="p-2 text-gray-500 dark:text-gray-400">{{ emptyMessage }}</div>
        </template>
      </AutoComplete>
      <!-- Over the empty input, so clicking it still focuses the input and opens the list. The offsets clear the
           2.5rem dropdown button and, left of it, the clear button, which the input's padding keeps typed text from -->
      <div
        v-if="chosenTopic && !isSearching"
        :class="[
          'pointer-events-none absolute inset-y-0 left-0 flex items-center px-3 overflow-hidden',
          canClear ? 'right-18' : 'right-10',
        ]"
      >
        <MatchTopicRow :topic="chosenTopic" />
      </div>
      <button
        v-if="canClear"
        type="button"
        class="absolute top-1/2 -translate-y-1/2 right-12 flex text-gray-400 hover:text-gray-600 dark:hover:text-gray-200 cursor-pointer"
        aria-label="Clear the topic"
        @click="emit('update:modelValue', null)"
      >
        <i class="pi pi-times" aria-hidden="true"></i>
      </button>
    </div>
    <MatchTopicSortMenu
      :sortKey="settings.sortKey"
      :sortDirection="settings.sortDirection"
      @update:sortKey="(sortKey) => updateSettings({ sortKey })"
      @update:sortDirection="(sortDirection) => updateSettings({ sortDirection })"
    />
    <MatchTopicFilterMenu
      :topics="topics"
      :topicsLeft="topicsLeft"
      :hiddenPriorities="settings.hiddenPriorities"
      :hiddenOwners="settings.hiddenOwners"
      :showUnavailable="settings.showUnavailable"
      @update:hiddenPriorities="(hiddenPriorities) => updateSettings({ hiddenPriorities })"
      @update:hiddenOwners="(hiddenOwners) => updateSettings({ hiddenOwners })"
      @update:showUnavailable="(showUnavailable) => updateSettings({ showUnavailable })"
    />
  </div>
</template>
