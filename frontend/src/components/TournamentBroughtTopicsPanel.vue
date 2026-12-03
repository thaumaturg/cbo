<script setup>
import TopicsTable from "@/components/TopicsTable.vue";
import { tournamentTopicsService } from "@/services/tournament-topics-service.js";
import { useAuthStore } from "@/stores/auth.js";
import { sameUsername } from "@/utils/username.js";
import Message from "primevue/message";
import MultiSelect from "primevue/multiselect";
import { computed, ref, watch } from "vue";

const props = defineProps({
  tournament: {
    type: Object,
    required: true,
  },
});

const authStore = useAuthStore();

// Every participant's tournament topics, grouped by who brought them, in priority order
const rows = ref([]);
const selectedUsernames = ref([]);
const isLoading = ref(false);
const loadError = ref(null);

const toRow = (tournamentTopic) => ({
  key: tournamentTopic.id,
  topicId: tournamentTopic.topicId,
  title: tournamentTopic.topicTitle,
  participantUsername: tournamentTopic.participantUsername,
  position: tournamentTopic.priorityIndex + 1,
  authorCount: tournamentTopic.authorCount,
  isPlayed: tournamentTopic.isPlayedInTournament,
  isHidden: !tournamentTopic.canView,
});

const usernameOptions = computed(() => [...new Set(rows.value.map((row) => row.participantUsername))]);
const isFiltered = computed(() => selectedUsernames.value.length > 0);
const shownRows = computed(() =>
  isFiltered.value ? rows.value.filter((row) => selectedUsernames.value.includes(row.participantUsername)) : rows.value,
);

// Only a topic's owner can bring it, so the one who brought it edits it on its own page; anyone else views it
// through the tournament
const topicRoute = (row) =>
  sameUsername(row.participantUsername, authStore.userName)
    ? { name: "topic-edit", params: { id: row.topicId } }
    : { name: "tournament-topic", params: { tournamentId: props.tournament.id, id: row.topicId } };

const load = async () => {
  isLoading.value = true;
  loadError.value = null;

  try {
    const result = await tournamentTopicsService.getAllTopics(props.tournament.id);
    if (result.success) {
      rows.value = result.data.map(toRow);
      selectedUsernames.value = selectedUsernames.value.filter((username) => usernameOptions.value.includes(username));
    } else {
      rows.value = [];
      loadError.value = result.message;
    }
  } catch (error) {
    rows.value = [];
    loadError.value = "Failed to load the tournament's topics. Please try again.";
    console.error("Error fetching brought topics:", error);
  } finally {
    isLoading.value = false;
  }
};

watch(() => [props.tournament.id, props.tournament.currentStage], load, { immediate: true });
</script>

<template>
  <div class="flex flex-col gap-4">
    <Message v-if="loadError" severity="error">{{ loadError }}</Message>

    <div class="flex flex-wrap items-center gap-2">
      <MultiSelect
        v-model="selectedUsernames"
        :options="usernameOptions"
        placeholder="All participants"
        aria-label="Brought by"
        filter
        showClear
        class="w-64"
        :disabled="isLoading"
      />
    </div>

    <TopicsTable
      :topics="shownRows"
      :loading="isLoading"
      :columns="['authorCount', 'isPlayed']"
      :topicRoute="topicRoute"
      :filtered="isFiltered"
      :groupBy="{ field: 'participantUsername', header: 'Brought by' }"
      showPosition
      dataKey="key"
      emptyMessage="No topics have been brought to this tournament yet"
    />
  </div>
</template>
