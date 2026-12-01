<script setup>
import { useAuthStore } from "@/stores/auth.js";

const authStore = useAuthStore();
</script>

<template>
  <main class="container mx-auto px-4 py-16">
    <section class="flex flex-col items-center gap-4 text-center">
      <h1 class="text-3xl font-bold">Welcome to Competitive Bracket Organizer</h1>
      <p class="text-lg text-gray-500 dark:text-gray-400">
        Organize tournaments in which participants bring topics and players compete in matches of rounds.
      </p>

      <p v-if="authStore.isAuthenticated" class="text-xl">Welcome back, {{ authStore.userName }}</p>
      <p v-else class="text-xl">Log in or register to get started</p>
    </section>
  </main>
</template>
