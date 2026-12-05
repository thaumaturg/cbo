<script setup>
import { topicService } from "@/services/topic-service.js";
import { tournamentService } from "@/services/tournament-service.js";
import { useAuthStore } from "@/stores/auth.js";
import Card from "primevue/card";
import { computed, onMounted, ref } from "vue";

const authStore = useAuthStore();

const topicsWritten = ref(null);
const tournamentsTakenPartIn = ref(null);

const stats = computed(() => [
  { label: "Total topics written", value: topicsWritten.value ?? "—" },
  { label: "Total tournaments taken part in", value: tournamentsTakenPartIn.value ?? "—" },
]);

// Reads the totals of one-item list pages until a stats endpoint replaces them (ADR-0015)
const fetchStats = async () => {
  const [topics, tournaments] = await Promise.all([
    topicService.getTopics({ isAuthor: true, pageSize: 1 }),
    tournamentService.getTournaments({ role: ["Player"], pageSize: 1 }),
  ]);

  if (topics.success) topicsWritten.value = topics.data.totalCount;
  if (tournaments.success) tournamentsTakenPartIn.value = tournaments.data.totalCount;
};

onMounted(() => {
  if (authStore.isAuthenticated) fetchStats();
});
</script>

<template>
  <main v-if="authStore.isAuthenticated" class="container mx-auto px-4 py-16 max-w-2xl">
    <h1 class="text-3xl font-bold mb-8">Welcome, {{ authStore.userName }}</h1>

    <div class="grid gap-4 sm:grid-cols-2">
      <Card v-for="stat in stats" :key="stat.label">
        <template #content>
          <p class="text-gray-500 dark:text-gray-400">{{ stat.label }}</p>
          <p class="text-3xl font-bold">{{ stat.value }}</p>
        </template>
      </Card>
    </div>
  </main>

  <main v-else class="container mx-auto px-4 py-16">
    <section class="flex flex-col items-center gap-4 text-center">
      <h1 class="text-3xl font-bold">Welcome to Competitive Bracket Organizer</h1>
      <p class="text-lg text-gray-500 dark:text-gray-400">
        Organize tournaments in which participants bring topics and players compete in matches of rounds.
      </p>
      <p class="text-xl">Log in or register to get started</p>
    </section>
  </main>
</template>
