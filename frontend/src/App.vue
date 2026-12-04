<script setup>
import { RouterView } from "vue-router";
import AppFooter from "@/components/AppFooter.vue";
import AppHeader from "@/components/AppHeader.vue";
import ConfirmDialog from "primevue/confirmdialog";
import Toast from "primevue/toast";
</script>

<template>
  <div class="flex min-h-dvh flex-col">
    <AppHeader></AppHeader>
    <div class="flex-1">
      <RouterView />
    </div>
    <AppFooter />
  </div>
  <ConfirmDialog />
  <Toast position="bottom-right" :breakpoints="{ '640px': { width: '100%', left: '0', right: '0' } }" />
</template>
