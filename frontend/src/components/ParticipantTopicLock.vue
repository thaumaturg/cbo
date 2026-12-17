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
  <!-- The status itself is the toggle: it shows the current state, and the tooltip names the action -->
  <Button
    v-if="canChange"
    v-tooltip.top="participant.areTopicsLocked ? 'Unlock topics' : 'Lock topics'"
    :icon="participant.areTopicsLocked ? 'pi pi-lock' : 'pi pi-lock-open'"
    :label="participant.areTopicsLocked ? 'Locked' : 'Unlocked'"
    :severity="participant.areTopicsLocked ? 'secondary' : 'warn'"
    size="small"
    outlined
    :loading="loading"
    :disabled="disabled"
    @click="$emit('change')"
  />
  <Tag
    v-else
    :value="participant.areTopicsLocked ? 'Locked' : 'Unlocked'"
    :icon="participant.areTopicsLocked ? 'pi pi-lock' : 'pi pi-lock-open'"
    :severity="participant.areTopicsLocked ? 'secondary' : 'warn'"
  />
</template>
