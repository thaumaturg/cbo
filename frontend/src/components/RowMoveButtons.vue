<script setup>
import Button from "primevue/button";
import { nextTick } from "vue";

// Moves a table row up or down by one, for touch screens, where PrimeVue's rows can't be dragged
defineProps({
  index: {
    type: Number,
    required: true,
  },
  rowCount: {
    type: Number,
    required: true,
  },
  disabled: {
    type: Boolean,
    default: false,
  },
});

const emit = defineEmits(["move"]);

// Scrolls along with the row, so the button stays under the finger and the next tap moves the same row again
const move = async (offset, event) => {
  const button = event.currentTarget;
  const top = button.getBoundingClientRect().top;

  emit("move", offset);
  await nextTick();
  window.scrollBy(0, button.getBoundingClientRect().top - top);
};
</script>

<template>
  <div class="flex touch-manipulation">
    <Button
      icon="pi pi-arrow-up"
      severity="secondary"
      text
      rounded
      aria-label="Move up"
      :disabled="disabled || index === 0"
      @click.stop="move(-1, $event)"
    />
    <Button
      icon="pi pi-arrow-down"
      severity="secondary"
      text
      rounded
      aria-label="Move down"
      :disabled="disabled || index === rowCount - 1"
      @click.stop="move(1, $event)"
    />
  </div>
</template>
