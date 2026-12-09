<script setup>
import TextareaField from "@/components/TextareaField.vue";
import { LIMITS, QUALIFICATION_LAYOUT_PRESETS, TOURNAMENT_DEFAULTS } from "@/domain/limits.js";
import { eager } from "@/includes/validation.js";
import { tournamentService } from "@/services/tournament-service.js";
import { toFormFailure } from "@/utils/error.js";
import { focusFirstInvalid } from "@/utils/focus.js";
import { stringifyQualificationLayout, parseQualificationLayout } from "@/utils/qualification-layout.js";
import Button from "primevue/button";
import InputNumber from "primevue/inputnumber";
import InputText from "primevue/inputtext";
import Message from "primevue/message";
import Select from "primevue/select";
import Textarea from "primevue/textarea";
import { computed, nextTick, ref, watch } from "vue";

const props = defineProps({
  // The tournament to edit, or null to create one.
  tournament: {
    type: Object,
    default: null,
  },
  readOnly: {
    type: Boolean,
    default: false,
  },
  submitLabel: {
    type: String,
    default: null,
  },
});

const emit = defineEmits(["saved", "update:dirty"]);

const {
  selectableTournamentSizes,
  titleLengthMin,
  titleLengthMax,
  descriptionLengthMax,
  topicsPerParticipantFloor,
  topicsPerParticipantCeiling,
  topicsMaxMultiplierPerRole,
} = LIMITS.tournaments;

const TITLE_RULES = `required|min:${titleLengthMin}|max:${titleLengthMax}`;
const DESCRIPTION_RULES = `max:${descriptionLengthMax}`;
const TOPICS_MAX_RULES = `required|min_value:${topicsPerParticipantFloor}|max_value:${topicsPerParticipantCeiling}`;
// The minimum is only a recommendation (ADR 0007), so the maximum is its only upper bound
const TOPICS_MIN_RULES = `required|min_value:${topicsPerParticipantFloor}|lte_field:@topicsPerParticipantMax`;
// Only the JSON's shape is checked here; whether the layout fits the tournament is the server's call
const QUALIFICATION_LAYOUT_RULES = (text) => parseQualificationLayout(text).error ?? true;

const toFormValues = (tournament) => ({
  title: tournament?.title || "",
  description: tournament?.description || "",
  tournamentSize: tournament?.tournamentSize ?? TOURNAMENT_DEFAULTS.tournamentSize,
  topicsPerParticipantMax: tournament?.topicsPerParticipantMax ?? TOURNAMENT_DEFAULTS.topicsPerParticipantMax,
  topicsPerParticipantMin: tournament?.topicsPerParticipantMin ?? TOURNAMENT_DEFAULTS.topicsPerParticipantMin,
  qualificationLayout: stringifyQualificationLayout(tournament?.qualificationLayout ?? []),
});

const initialValues = toFormValues(props.tournament);

const FORM_FIELDS = Object.keys(initialValues);

const isCreate = computed(() => !props.tournament);

const tournamentSizeOptions = selectableTournamentSizes.map((size) => ({ value: size, label: `${size} players` }));

const presetsFor = (tournamentSize) => QUALIFICATION_LAYOUT_PRESETS[tournamentSize] ?? [];

// The select only triggers a load: it shows the picked preset for a moment, then clears.
const pickedPreset = ref(null);

const loadPreset = async (preset, setFieldValue) => {
  pickedPreset.value = preset;
  if (preset) {
    setFieldValue("qualificationLayout", stringifyQualificationLayout(preset.matches));
  }
  await nextTick();
  pickedPreset.value = null;
};

const resolvedSubmitLabel = computed(
  () => props.submitLabel ?? (isCreate.value ? "Create Tournament" : "Save Changes"),
);

const formStatus = ref("idle"); // idle | loading | error
const generalError = ref(null);
const veeFormRef = ref(null);

const isFormProcessing = computed(() => formStatus.value === "loading");
const dirty = computed(() => veeFormRef.value?.meta.dirty ?? false);

watch(dirty, (value) => emit("update:dirty", value));

const reset = () => {
  formStatus.value = "idle";
  generalError.value = null;
  veeFormRef.value?.resetForm({ values: toFormValues(props.tournament) });
};

// A new or reloaded tournament replaces whatever the form holds.
watch(() => props.tournament, reset);

const onSubmit = async (values, { setErrors }) => {
  if (props.readOnly) {
    return;
  }

  formStatus.value = "loading";
  generalError.value = null;

  try {
    const tournamentData = {
      title: values.title,
      description: values.description || null,
      tournamentSize: values.tournamentSize,
      topicsPerParticipantMax: values.topicsPerParticipantMax,
      topicsPerParticipantMin: values.topicsPerParticipantMin,
      qualificationLayout: parseQualificationLayout(values.qualificationLayout).layout,
    };

    const result = isCreate.value
      ? await tournamentService.createTournament(tournamentData)
      : await tournamentService.updateTournament(props.tournament.id, tournamentData);

    if (result.success) {
      formStatus.value = "idle";
      if (!isCreate.value) {
        // The saved values are the new baseline, so the form is clean even if the host keeps its prop.
        veeFormRef.value?.resetForm({ values: toFormValues(result.data) });
      }
      emit("saved", result.data);
    } else {
      const failure = toFormFailure(result, FORM_FIELDS);
      const layoutErrors = result.errors?.qualificationLayout;
      if (layoutErrors?.length > 0) {
        // One problem per line under the editor
        failure.fieldErrors.qualificationLayout = layoutErrors.join("\n");
      }
      formStatus.value = "error";
      generalError.value = failure.banner;
      setErrors(failure.fieldErrors);
      await focusFirstInvalid(veeFormRef.value?.$el);
    }
  } catch {
    formStatus.value = "error";
    generalError.value = "An unexpected error occurred. Please try again.";
  }
};

const onInvalidSubmit = () => focusFirstInvalid(veeFormRef.value?.$el);

defineExpose({ reset, dirty });
</script>

<template>
  <VeeForm
    ref="veeFormRef"
    :initial-values="initialValues"
    @submit="onSubmit"
    @invalid-submit="onInvalidSubmit"
    v-slot="{ values, setFieldValue }"
  >
    <!-- Settings on the left, the qualification layout on the right; stacked on narrow screens -->
    <div class="grid grid-cols-1 lg:grid-cols-2 gap-x-8 gap-y-6 mb-6">
      <div>
        <!-- Basic Information -->
        <div class="mb-6">
          <h3 class="text-lg font-semibold mb-4">Basic Information</h3>

          <!-- Title -->
          <div class="flex flex-col gap-1 mb-4">
            <div class="flex items-center gap-4">
              <label for="title" class="font-semibold w-32">Title *</label>
              <VeeField name="title" label="Title" :rules="TITLE_RULES" v-slot="slot">
                <InputText v-bind="eager(slot)" id="title" class="flex-auto min-w-0" :disabled="readOnly" />
              </VeeField>
            </div>
            <ErrorMessage name="title" v-slot="{ message }">
              <Message severity="error" variant="simple">{{ message }}</Message>
            </ErrorMessage>
          </div>

          <!-- Description -->
          <div class="flex flex-col gap-1">
            <div class="flex items-start gap-4">
              <label :for="readOnly ? undefined : 'description'" class="font-semibold w-32 pt-2">Description</label>
              <VeeField name="description" label="Description" :rules="DESCRIPTION_RULES" v-slot="slot">
                <TextareaField
                  v-bind="eager(slot)"
                  id="description"
                  class="flex-auto min-w-0"
                  rows="3"
                  :read-only="readOnly"
                />
              </VeeField>
            </div>
            <ErrorMessage name="description" v-slot="{ message }">
              <Message severity="error" variant="simple">{{ message }}</Message>
            </ErrorMessage>
          </div>
        </div>

        <!-- Tournament Settings -->
        <div>
          <h3 class="text-lg font-semibold mb-4">Tournament Settings</h3>

          <div class="grid grid-cols-2 gap-4">
            <!-- Tournament Size -->
            <div class="flex flex-col gap-1">
              <span id="tournamentSizeLabel" class="font-semibold text-sm">Tournament Size</span>
              <VeeField name="tournamentSize" label="Tournament size" v-slot="slot">
                <Select
                  v-bind="eager(slot)"
                  ariaLabelledby="tournamentSizeLabel"
                  :options="tournamentSizeOptions"
                  optionLabel="label"
                  optionValue="value"
                  :disabled="readOnly || tournamentSizeOptions.length === 1"
                />
              </VeeField>
              <ErrorMessage name="tournamentSize" v-slot="{ message }">
                <Message severity="error" variant="simple">{{ message }}</Message>
              </ErrorMessage>
            </div>

            <!-- Topics Per Participant Min -->
            <div class="flex flex-col gap-1">
              <label for="topicsPerParticipantMin" class="font-semibold text-sm">Topics Per Participant Min</label>
              <VeeField
                name="topicsPerParticipantMin"
                label="Minimum topics per participant"
                :rules="TOPICS_MIN_RULES"
                v-slot="slot"
              >
                <InputNumber
                  v-bind="eager(slot)"
                  inputId="topicsPerParticipantMin"
                  :min="topicsPerParticipantFloor"
                  :max="topicsPerParticipantCeiling"
                  showButtons
                  fluid
                  :disabled="readOnly"
                />
              </VeeField>
              <Message severity="secondary" variant="simple" size="small">
                For information only. Participants aren't required to bring this many.
              </Message>
              <ErrorMessage name="topicsPerParticipantMin" v-slot="{ message }">
                <Message severity="error" variant="simple">{{ message }}</Message>
              </ErrorMessage>
            </div>

            <!-- Topics Per Participant Max -->
            <div class="flex flex-col gap-1">
              <label for="topicsPerParticipantMax" class="font-semibold text-sm">Topics Per Participant Max</label>
              <VeeField
                name="topicsPerParticipantMax"
                label="Maximum topics per participant"
                :rules="TOPICS_MAX_RULES"
                v-slot="slot"
              >
                <InputNumber
                  v-bind="eager(slot)"
                  inputId="topicsPerParticipantMax"
                  :min="topicsPerParticipantFloor"
                  :max="topicsPerParticipantCeiling"
                  showButtons
                  fluid
                  :disabled="readOnly"
                />
              </VeeField>
              <Message severity="secondary" variant="simple" size="small">
                For each Player and Guest. Organizers may bring {{ topicsMaxMultiplierPerRole.Organizer }}×, the Creator
                {{ topicsMaxMultiplierPerRole.Creator }}× as many.
              </Message>
              <ErrorMessage name="topicsPerParticipantMax" v-slot="{ message }">
                <Message severity="error" variant="simple">{{ message }}</Message>
              </ErrorMessage>
            </div>

            <!-- Load Preset -->
            <div class="flex flex-col gap-1">
              <span id="loadPresetLabel" class="font-semibold text-sm">Load Preset</span>
              <Select
                :modelValue="pickedPreset"
                ariaLabelledby="loadPresetLabel"
                :options="presetsFor(values.tournamentSize)"
                optionLabel="name"
                :placeholder="
                  presetsFor(values.tournamentSize).length > 0 ? 'Pick a preset layout' : 'No preset layouts'
                "
                :disabled="readOnly || presetsFor(values.tournamentSize).length === 0"
                @update:modelValue="loadPreset($event, setFieldValue)"
              />
              <Message severity="secondary" variant="simple" size="small"> Replaces the qualification layout. </Message>
            </div>
          </div>
        </div>
      </div>

      <!-- Qualification Layout -->
      <div class="flex flex-col gap-1">
        <h3 class="text-lg font-semibold mb-3">
          <label for="qualificationLayout">Qualification Layout</label>
        </h3>
        <VeeField
          name="qualificationLayout"
          label="Qualification layout"
          :rules="QUALIFICATION_LAYOUT_RULES"
          v-slot="slot"
        >
          <Textarea
            v-bind="eager(slot)"
            id="qualificationLayout"
            class="w-full flex-auto font-mono text-sm"
            rows="16"
            spellcheck="false"
            :disabled="readOnly"
          />
        </VeeField>
        <Message severity="secondary" variant="simple" size="small">
          One list of seeds per match, in match order. Seed 1 is the top seed.
        </Message>
        <ErrorMessage name="qualificationLayout" v-slot="{ message }">
          <Message severity="error" variant="simple" class="whitespace-pre-line">{{ message }}</Message>
        </ErrorMessage>
      </div>
    </div>

    <!-- Status Messages -->
    <div class="mb-4" v-if="formStatus === 'loading'">
      <Message severity="info">{{ isCreate ? "Creating" : "Updating" }} the tournament, please wait.</Message>
    </div>
    <div class="mb-4" v-if="formStatus === 'error' && generalError">
      <Message severity="error">{{ generalError }}</Message>
    </div>

    <!-- Action Buttons: hosts lay out their own, hide submit when readOnly, and keep it type="submit". -->
    <slot name="actions" v-bind="{ submitting: isFormProcessing, dirty, reset, readOnly }">
      <div v-if="!readOnly" class="flex justify-end gap-2">
        <Button type="submit" :label="resolvedSubmitLabel" :disabled="isFormProcessing" />
      </div>
    </slot>
  </VeeForm>
</template>
