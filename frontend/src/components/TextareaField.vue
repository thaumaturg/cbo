<script setup>
import LinkifiedText from "@/components/LinkifiedText.vue";
import Textarea from "primevue/textarea";
import { useAttrs } from "vue";

// Free text a user can't edit is shown as text, not as a disabled Textarea, so its links stay clickable.
// Other attributes (`id`, `rows`, `disabled`, `onUpdate:modelValue`, …) go to the Textarea.
defineOptions({ inheritAttrs: false });

defineProps({
  modelValue: {
    type: String,
    default: "",
  },
  readOnly: {
    type: Boolean,
    default: false,
  },
});

const attrs = useAttrs();
</script>

<template>
  <div v-if="readOnly" :id="attrs.id" :class="['read-only-field', attrs.class]">
    <LinkifiedText v-if="modelValue" :text="modelValue" />
    <span v-else class="text-gray-400">—</span>
  </div>
  <Textarea v-else v-bind="attrs" :modelValue="modelValue" />
</template>

<style scoped>
/* Looks like a disabled Textarea, but keeps the regular text color so it reads as content */
.read-only-field {
  background: var(--p-form-field-disabled-background);
  border: 1px solid var(--p-form-field-border-color);
  border-radius: var(--p-form-field-border-radius);
  color: var(--p-form-field-color);
  padding: var(--p-form-field-padding-y) var(--p-form-field-padding-x);
}
</style>
