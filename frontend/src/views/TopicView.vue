<script setup>
import FriendPicker from "@/components/FriendPicker.vue";
import TextareaField from "@/components/TextareaField.vue";
import TournamentsTable from "@/components/TournamentsTable.vue";
import { LIMITS } from "@/domain/limits.js";
import { eager } from "@/includes/validation.js";
import { useAuthStore } from "@/stores/auth.js";
import { parseClipboardTable } from "@/utils/clipboard-parser.js";
import { toFormErrors } from "@/utils/error.js";
import { focusFirstInvalid } from "@/utils/focus.js";
import { useNotify } from "@/utils/notify.js";
import { parseTopicBlocks } from "@/utils/topic-import-parser.js";
import { useUnsavedChangesGuard } from "@/utils/unsaved-changes.js";
import { TOPIC_FIELDS, useTopicViewModel } from "@/view-models/topic/use-topic-view-model.js";
import Button from "primevue/button";
import Column from "primevue/column";
import DataTable from "primevue/datatable";
import InputNumber from "primevue/inputnumber";
import InputText from "primevue/inputtext";
import Message from "primevue/message";
import { useConfirm } from "primevue/useconfirm";
import { computed, reactive, ref, watch } from "vue";
import { RouterLink, useRoute, useRouter } from "vue-router";

const router = useRouter();
const route = useRoute();
const notify = useNotify();
const confirm = useConfirm();
const authStore = useAuthStore();

const TOPIC_ROUTE_NAMES = ["topic-new", "topic-edit", "tournament-topic"];
const AUTHORS_MAX_HINT = `A topic can have at most ${LIMITS.topics.authorsMax} authors.`;

const vm = reactive(
  useTopicViewModel({
    topicId: () => route.params.id ?? null,
    tournamentId: () => (route.name === "tournament-topic" ? route.params.tournamentId : null),
    currentUsername: () => authStore.userName,
  }),
);

// Back goes to the match the topic was opened from, else to the tournament's Brought Topics
const backRoute = computed(() => {
  if (!vm.isTournamentTopic) return { name: "topics" };
  const { tournamentId } = route.params;
  return route.query.matchId
    ? { name: "match-view", params: { tournamentId, matchId: route.query.matchId } }
    : { name: "tournament-view", params: { tournamentId }, query: { tab: "brought-topics" } };
});

// What follows each locking tournament's title in a list of them: "A, B and C"
const listSeparator = (index) => {
  const remaining = vm.lockingTournaments.length - 1 - index;
  if (remaining === 0) return "";
  return remaining === 1 ? " and " : ", ";
};

const deleteLockedHint = computed(() => {
  if (vm.topic?.isPlayed) return "Played topics can't be deleted.";
  const titles = vm.lockingTournaments.map((tournament, index) => `"${tournament.title}"${listSeparator(index)}`);
  return `Its content is locked in ${titles.join("")}, so it can't be deleted.`;
});

const pageTitle = computed(() => {
  if (vm.readOnly) return "View Topic";
  return vm.isEditMode ? "Edit Topic" : "Create New Topic";
});

const formRef = ref(null);

useUnsavedChangesGuard(() => vm.isDirty);

// Enter in the picker's box picks a friend or does nothing; it doesn't save the topic
const keepPickerFromSubmitting = (event) => {
  if (event.target.getAttribute("role") === "combobox") event.preventDefault();
};

const loadTopic = async () => {
  const result = await vm.load();
  if (result && !result.success) {
    notify.error("Load Failed", result.message);
    router.push(backRoute.value);
  }
};

// The router keeps this component when going from /topics/new to /topics/:id, so follow the route
watch(
  () => route.params.id,
  () => {
    if (TOPIC_ROUTE_NAMES.includes(route.name)) loadTopic();
  },
  { immediate: true },
);

// A whole topic, in the bulk import's format: title row, header row with the description, then question rows
const handlePaste = (event) => {
  if (vm.contentReadOnly || !event.clipboardData) return;

  const rows = parseClipboardTable(event.clipboardData, { keepBlankRows: true });
  const [pasted] = parseTopicBlocks(rows).topics;
  // Not a topic, such as plain text pasted into the title, so let the browser paste it
  if (!pasted) return;
  event.preventDefault();

  vm.applyPastedTopic(pasted);

  notify.success("Topic pasted", "The title, description and questions were pasted from the clipboard.");
};

const onInvalidSubmit = () => {
  // Also validate questions when VeeValidate's validation fails
  vm.validateAllQuestions();
  focusFirstInvalid(formRef.value?.$el);
};

const onSubmit = async (values, { setErrors }) => {
  // Read first: isEditMode follows the route, which changes only after the replace below
  const isCreating = !vm.isEditMode;
  const result = await vm.save();

  if (!result) {
    await focusFirstInvalid(formRef.value?.$el);
  } else if (result.success) {
    const verb = isCreating ? "created" : "updated";
    notify.success(`Topic ${verb}`, `"${result.data.title}" was ${verb}.`);
    if (isCreating) {
      await router.replace({ name: "topic-edit", params: { id: result.data.id } });
    }
  } else {
    setErrors(toFormErrors(result.errors, TOPIC_FIELDS));
    await focusFirstInvalid(formRef.value?.$el);
  }
};

const handleDelete = () => {
  const { title } = vm.topic;

  confirm.require({
    message: `Are you sure you want to delete "${title}"?`,
    header: "Delete Topic",
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Delete", severity: "danger" },
    accept: async () => {
      const result = await vm.remove();

      if (result.success) {
        notify.success("Topic deleted", `"${title}" was deleted.`);
        router.push({ name: "topics" });
      } else {
        notify.error("Delete Failed", result.message);
      }
    },
  });
};
</script>

<template>
  <main class="container mx-auto px-4 py-8">
    <!-- Page Header -->
    <div class="mb-8">
      <h1 class="text-3xl font-bold text-gray-900 dark:text-gray-100">
        {{ pageTitle }}
      </h1>
    </div>

    <Message v-if="vm.isTournamentTopic && !vm.isLoading" severity="info" class="mb-8">
      You're viewing this topic as part of the tournament, so it can't be changed here.
    </Message>
    <Message v-else-if="vm.isCoAuthoredTopic && !vm.isLoading" severity="info" class="mb-8">
      You're a co-author of this topic, so only its owner, {{ vm.ownerUsername }}, can change or delete it.
    </Message>
    <Message v-else-if="vm.isContentLocked && !vm.isLoading" severity="info" class="mb-8">
      <template v-if="vm.topic.isPlayed">This topic has been played, so only its authors can be changed.</template>
      <template v-else>
        This topic's content is locked in
        {{ vm.lockingTournaments.length === 1 ? "the tournament" : "the tournaments" }}
        <template v-for="(tournament, index) in vm.lockingTournaments" :key="tournament.id"
          ><RouterLink
            :to="{ name: 'tournament-view', params: { tournamentId: tournament.id } }"
            class="font-semibold hover:underline"
            >{{ tournament.title }}</RouterLink
          >{{ listSeparator(index) }}</template
        >, so only its authors can be changed. It can change again once the Creator unlocks the topics of whoever brings
        it there.
      </template>
    </Message>

    <!-- Loading State -->
    <div v-if="vm.isLoading" class="text-center py-12">
      <div class="text-gray-500 dark:text-gray-400">
        <i class="pi pi-spin pi-spinner text-4xl mb-4 block"></i>
        <p class="text-lg">Loading topic...</p>
      </div>
    </div>

    <!-- Form -->
    <VeeForm v-else ref="formRef" @submit="onSubmit" @invalid-submit="onInvalidSubmit" class="space-y-8">
      <!-- Topic Card: title, description and questions, pasted together -->
      <div class="bg-white dark:bg-gray-800 rounded-xl shadow-md p-6" @paste="handlePaste">
        <h2 class="text-xl font-semibold text-gray-900 dark:text-gray-100 flex items-center gap-2 mb-6">
          <i class="pi pi-book text-blue-500"></i>
          Topic
        </h2>

        <div
          v-if="!vm.contentReadOnly"
          class="mb-6 p-3 bg-blue-50 dark:bg-blue-900/20 rounded-lg border border-blue-200 dark:border-blue-800"
        >
          <p class="text-sm text-blue-700 dark:text-blue-300">
            <strong>Paste Format:</strong> Copy a whole topic from Google Sheets, as for Import Topics: a title row, a
            header row (column A can hold the topic's description), then one row per question with Cost, Question,
            Answer and Comment in columns A-D. Paste it anywhere in this section to replace the title, description and
            questions.
          </p>
        </div>

        <div class="grid grid-cols-1 md:grid-cols-2 gap-6 mb-8">
          <!-- Title -->
          <div class="flex flex-col gap-2">
            <label for="title" class="font-semibold text-gray-700 dark:text-gray-300">Title *</label>
            <VeeField
              name="title"
              label="Title"
              :rules="`required|max:${LIMITS.topics.titleLengthMax}`"
              v-model="vm.formData.title"
              v-slot="slot"
            >
              <InputText
                v-bind="eager(slot)"
                id="title"
                class="w-full"
                placeholder="Enter topic title"
                :disabled="vm.contentDisabled"
              />
            </VeeField>
            <ErrorMessage name="title" v-slot="{ message }">
              <Message severity="error" variant="simple">{{ message }}</Message>
            </ErrorMessage>
          </div>

          <!-- Description -->
          <div class="flex flex-col gap-2 md:col-span-2">
            <label
              :for="vm.contentReadOnly ? undefined : 'description'"
              class="font-semibold text-gray-700 dark:text-gray-300"
            >
              Description
            </label>
            <VeeField
              name="description"
              label="Description"
              :rules="`max:${LIMITS.topics.descriptionLengthMax}`"
              v-model="vm.formData.description"
              v-slot="slot"
            >
              <TextareaField
                v-bind="eager(slot)"
                id="description"
                rows="3"
                class="w-full"
                placeholder="Enter topic description (optional)"
                :read-only="vm.contentReadOnly"
                :disabled="vm.contentDisabled"
              />
            </VeeField>
            <ErrorMessage name="description" v-slot="{ message }">
              <Message severity="error" variant="simple">{{ message }}</Message>
            </ErrorMessage>
          </div>
        </div>

        <h3 class="text-lg font-semibold text-gray-900 dark:text-gray-100 flex items-center gap-2 mb-4">
          <i class="pi pi-list text-blue-500"></i>
          Questions
        </h3>

        <DataTable
          :value="vm.questions"
          editMode="cell"
          dataKey="questionNumber"
          class="editable-cells-table"
          responsiveLayout="scroll"
          stripedRows
        >
          <Column field="questionNumber" header="#" style="width: 50px" class="text-center">
            <template #body="{ data }">
              <span class="font-bold text-gray-600 dark:text-gray-400">{{ data.questionNumber }}</span>
            </template>
          </Column>

          <Column field="cost" header="Cost *" style="width: 120px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <InputNumber
                  :model-value="data.cost"
                  @update:model-value="(value) => vm.onCellUpdate(index, 'cost', value)"
                  @blur="vm.onCellBlur(index, 'cost')"
                  class="w-full"
                  :inputClass="['w-full text-center', vm.hasFieldError(index, 'cost') ? 'p-invalid' : '']"
                  :invalid="vm.hasFieldError(index, 'cost')"
                  :disabled="vm.contentDisabled"
                />
                <small v-if="vm.hasFieldError(index, 'cost')" class="text-red-500 text-xs">
                  {{ vm.getFieldError(index, "cost") }}
                </small>
              </div>
            </template>
          </Column>

          <Column field="text" header="Question *" style="min-width: 300px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <TextareaField
                  :model-value="data.text"
                  @update:model-value="(value) => vm.onCellUpdate(index, 'text', value)"
                  @blur="vm.onCellBlur(index, 'text')"
                  class="w-full"
                  :class="{ 'p-invalid': vm.hasFieldError(index, 'text') }"
                  placeholder="Enter question"
                  rows="3"
                  autoResize
                  :invalid="vm.hasFieldError(index, 'text')"
                  :read-only="vm.contentReadOnly"
                  :disabled="vm.contentDisabled"
                />
                <small v-if="vm.hasFieldError(index, 'text')" class="text-red-500 text-xs">
                  {{ vm.getFieldError(index, "text") }}
                </small>
              </div>
            </template>
          </Column>

          <Column field="answer" header="Answer *" style="min-width: 200px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <TextareaField
                  :model-value="data.answer"
                  @update:model-value="(value) => vm.onCellUpdate(index, 'answer', value)"
                  @blur="vm.onCellBlur(index, 'answer')"
                  class="w-full"
                  :class="{ 'p-invalid': vm.hasFieldError(index, 'answer') }"
                  placeholder="Enter answer"
                  rows="3"
                  autoResize
                  :invalid="vm.hasFieldError(index, 'answer')"
                  :read-only="vm.contentReadOnly"
                  :disabled="vm.contentDisabled"
                />
                <small v-if="vm.hasFieldError(index, 'answer')" class="text-red-500 text-xs">
                  {{ vm.getFieldError(index, "answer") }}
                </small>
              </div>
            </template>
          </Column>

          <Column field="comment" header="Comment" style="min-width: 200px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <TextareaField
                  :model-value="data.comment"
                  @update:model-value="(value) => vm.onCellUpdate(index, 'comment', value)"
                  @blur="vm.onCellBlur(index, 'comment')"
                  class="w-full"
                  :class="{ 'p-invalid': vm.hasFieldError(index, 'comment') }"
                  placeholder="Optional comment"
                  rows="3"
                  autoResize
                  :invalid="vm.hasFieldError(index, 'comment')"
                  :read-only="vm.contentReadOnly"
                  :disabled="vm.contentDisabled"
                />
                <small v-if="vm.hasFieldError(index, 'comment')" class="text-red-500 text-xs">
                  {{ vm.getFieldError(index, "comment") }}
                </small>
              </div>
            </template>
          </Column>

          <Column v-if="!vm.contentReadOnly" style="width: 60px" class="text-center">
            <template #body="{ index }">
              <Button
                type="button"
                icon="pi pi-trash"
                severity="danger"
                text
                rounded
                aria-label="Remove question"
                :disabled="!vm.canRemoveQuestion || vm.isBusy"
                @click="vm.removeQuestion(index)"
              />
            </template>
          </Column>
        </DataTable>

        <div class="flex items-center justify-between gap-4 mt-4">
          <Button
            v-if="!vm.contentReadOnly"
            type="button"
            label="Add Question"
            icon="pi pi-plus"
            outlined
            :disabled="!vm.canAddQuestion || vm.isBusy"
            @click="vm.addQuestion"
          />
          <span class="ml-auto text-right text-sm text-gray-500 dark:text-gray-400">
            <span :class="{ 'text-red-500 font-medium': vm.questionCountError }">
              {{ vm.questions.length }} / {{ LIMITS.topics.questionsMax }} questions
            </span>
            ·
            <span :class="{ 'text-red-500 font-medium': vm.totalCostError }">
              total cost {{ vm.totalCost }} / {{ LIMITS.topics.questionsCostTotalMax }}
            </span>
          </span>
        </div>
        <Message v-if="vm.questionCountError && !vm.contentReadOnly" severity="error" variant="simple" class="mt-2">
          {{ vm.questionCountError }}
        </Message>
        <Message v-if="vm.totalCostError && !vm.contentReadOnly" severity="error" variant="simple" class="mt-2">
          {{ vm.totalCostError }}
        </Message>
      </div>

      <!-- Authors, with the topic's tournaments beside them on wide screens -->
      <div class="grid grid-cols-1 gap-8 items-start" :class="{ 'xl:grid-cols-2': vm.showTournaments }">
        <!-- Authors Card -->
        <div class="bg-white dark:bg-gray-800 rounded-xl shadow-md p-6">
          <h2 class="text-xl font-semibold text-gray-900 dark:text-gray-100 flex items-center gap-2 mb-6">
            <i class="pi pi-users text-blue-500"></i>
            Authors
          </h2>

          <div v-if="!vm.readOnly" class="flex flex-col gap-3 mb-4">
            <div class="flex gap-2">
              <div class="flex-1" @keydown.enter="keepPickerFromSubmitting">
                <FriendPicker
                  :exclude-usernames="vm.addedUsernames"
                  :disabled="vm.isBusy || !vm.canAddAuthor"
                  @pick="vm.pickAuthor"
                />
              </div>
              <Button
                v-if="!vm.ownerIsListed"
                type="button"
                label="Add me"
                icon="pi pi-user-plus"
                outlined
                class="self-start"
                :disabled="vm.isBusy || !vm.canAddAuthor"
                @click="vm.addOwner"
              />
            </div>

            <div class="flex flex-col gap-1">
              <label for="newAuthorUsername" class="text-sm text-gray-600 dark:text-gray-400">
                Not on your friend list? Add by username
              </label>
              <div class="flex gap-2">
                <div class="flex-1 flex flex-col gap-1">
                  <InputText
                    id="newAuthorUsername"
                    v-model="vm.newAuthorUsername"
                    placeholder="Username"
                    class="w-full"
                    :invalid="!!vm.addAuthorError"
                    :disabled="vm.isBusy || !vm.canAddAuthor"
                    @keydown.enter.prevent="vm.addAuthorByUsername"
                  />
                  <Message v-if="vm.addAuthorError" severity="error" variant="simple">{{ vm.addAuthorError }}</Message>
                </div>
                <Button
                  type="button"
                  label="Add"
                  icon="pi pi-plus"
                  outlined
                  class="self-start"
                  :disabled="vm.isBusy || !vm.canAddAuthor"
                  @click="vm.addAuthorByUsername"
                />
              </div>
            </div>

            <Message v-if="!vm.canAddAuthor" severity="secondary" variant="simple" size="small">
              {{ AUTHORS_MAX_HINT }}
            </Message>
          </div>

          <Message v-if="vm.authorListError" severity="error" variant="simple" class="mb-4">
            {{ vm.authorListError }}
          </Message>

          <DataTable :value="vm.authorRows" dataKey="username" stripedRows>
            <template #empty>
              <span class="text-gray-500 dark:text-gray-400">No authors listed.</span>
            </template>

            <Column header="Username">
              <template #body="{ data }">
                <div class="flex flex-col gap-1">
                  <span
                    :tabindex="vm.authorErrors[data.authorIndex] ? -1 : undefined"
                    :aria-invalid="vm.authorErrors[data.authorIndex] ? 'true' : undefined"
                  >
                    {{ data.username }}
                  </span>
                  <small v-if="vm.authorErrors[data.authorIndex]" class="text-red-500 text-xs">
                    {{ vm.authorErrors[data.authorIndex] }}
                  </small>
                </div>
              </template>
            </Column>

            <Column v-if="!vm.readOnly" style="width: 60px" class="text-center">
              <template #body="{ data }">
                <Button
                  type="button"
                  icon="pi pi-trash"
                  severity="danger"
                  text
                  rounded
                  aria-label="Remove author"
                  :disabled="vm.isBusy"
                  @click="vm.removeAuthor(data.authorIndex)"
                />
              </template>
            </Column>
          </DataTable>
        </div>

        <!-- Tournaments Card -->
        <div v-if="vm.showTournaments" class="bg-white dark:bg-gray-800 rounded-xl shadow-md p-6">
          <h2 class="text-xl font-semibold text-gray-900 dark:text-gray-100 flex items-center gap-2 mb-6">
            <i class="pi pi-trophy text-blue-500"></i>
            Tournaments
          </h2>

          <TournamentsTable :tournaments="vm.topic.tournaments" />
        </div>
      </div>

      <!-- Status Messages -->
      <div v-if="vm.formStatus === 'loading'" class="mb-4">
        <Message severity="info">{{ vm.isEditMode ? "Updating" : "Creating" }} the topic, please wait.</Message>
      </div>
      <div v-if="vm.formStatus === 'error' && vm.generalError" class="mb-4">
        <Message severity="error">{{ vm.generalError }}</Message>
      </div>

      <!-- Action Buttons -->
      <div class="flex items-center gap-4 pt-4">
        <!-- The span shows the tooltip, since a disabled button gets no mouse events -->
        <span
          v-if="vm.isEditMode && !vm.isOthersTopic"
          v-tooltip.top="{ value: deleteLockedHint, disabled: !vm.isContentLocked }"
        >
          <Button
            type="button"
            label="Delete Topic"
            icon="pi pi-trash"
            severity="danger"
            outlined
            :disabled="vm.isContentLocked || vm.isBusy"
            :loading="vm.isDeleting"
            @click="handleDelete"
          />
        </span>
        <div class="ml-auto flex gap-4">
          <RouterLink :to="backRoute" custom v-slot="{ navigate }">
            <Button
              type="button"
              :label="vm.readOnly ? 'Back' : 'Cancel'"
              severity="secondary"
              outlined
              :icon="vm.readOnly ? 'pi pi-arrow-left' : 'pi pi-times'"
              @click="navigate"
              :disabled="vm.isBusy"
            />
          </RouterLink>
          <Button
            v-if="!vm.readOnly"
            type="submit"
            :label="vm.isEditMode ? 'Save Changes' : 'Create Topic'"
            icon="pi pi-check"
            :disabled="vm.isBusy"
            :loading="vm.isFormProcessing"
          />
        </div>
      </div>
    </VeeForm>
  </main>
</template>

<style scoped></style>
