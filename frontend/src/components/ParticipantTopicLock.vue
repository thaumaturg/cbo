<script setup>
import Button from "primevue/button";
import Tag from "primevue/tag";

defineProps({
  participant: {
    type: Object,
    required: true,
  },
  // Only the Creator can unlock and lock a participant's topics here
  canChange: {
    type: Boolean,
    default: false,
  },
  loading: {
    type: Boolean,
    default: false,
  },
  disabled: {
    type: Boolean,
    default: false,
  },
});

defineEmits(["change"]);
</script>

<template>
  <div class="flex items-center gap-1">
    <Tag
      :value="participant.areTopicsLocked ? 'Locked' : 'Unlocked'"
      :icon="participant.areTopicsLocked ? 'pi pi-lock' : 'pi pi-lock-open'"
      :severity="participant.areTopicsLocked ? 'secondary' : 'warn'"
    />
    <Button
      v-if="canChange"
      :icon="participant.areTopicsLocked ? 'pi pi-lock-open' : 'pi pi-lock'"
      :label="participant.areTopicsLocked ? 'Unlock topics' : 'Lock topics'"
      size="small"
      severity="secondary"
      text
      :loading="loading"
      :disabled="disabled"
      @click="$emit('change')"
    />
  </div>
</template>
