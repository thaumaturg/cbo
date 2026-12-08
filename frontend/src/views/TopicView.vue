<script setup>
import FriendPicker from "@/components/FriendPicker.vue";
import TextareaField from "@/components/TextareaField.vue";
import TournamentsTable from "@/components/TournamentsTable.vue";
import { LIMITS } from "@/domain/limits.js";
import { eager } from "@/includes/validation.js";
import { topicService } from "@/services/topic-service.js";
import { tournamentTopicsService } from "@/services/tournament-topics-service.js";
import { useAuthStore } from "@/stores/auth.js";
import { parseClipboardTable } from "@/utils/clipboard-parser.js";
import { toFormErrors, toFormFailure } from "@/utils/error.js";
import { focusFirstInvalid } from "@/utils/focus.js";
import { useNotify } from "@/utils/notify.js";
import { parseTopicBlocks } from "@/utils/topic-import-parser.js";
import { useUnsavedChangesGuard } from "@/utils/unsaved-changes.js";
import { byUsername, sameUsername } from "@/utils/username.js";
import Button from "primevue/button";
import Column from "primevue/column";
import DataTable from "primevue/datatable";
import InputNumber from "primevue/inputnumber";
import InputText from "primevue/inputtext";
import Message from "primevue/message";
import { useConfirm } from "primevue/useconfirm";
import { computed, ref, watch } from "vue";
import { RouterLink, useRoute, useRouter } from "vue-router";

const router = useRouter();
const route = useRoute();
const notify = useNotify();
const confirm = useConfirm();
const authStore = useAuthStore();

const TOPIC_ROUTE_NAMES = ["topic-new", "topic-edit", "tournament-topic"];
const AUTHORS_MAX_HINT = `A topic can have at most ${LIMITS.topics.authorsMax} authors.`;
// The topic's own VeeFields, which show the server's errors for the same API fields
const TOPIC_FIELDS = ["title", "description"];

const isEditMode = computed(() => route.params.id && route.params.id !== "new");
const topicId = computed(() => (isEditMode.value ? route.params.id : null));

// A topic of a tournament, opened from it by someone who may not own it: only ever viewed
const isTournamentTopic = computed(() => route.name === "tournament-topic");
// Back goes to the match the topic was opened from, else to the tournament's Brought Topics
const backRoute = computed(() => {
  if (!isTournamentTopic.value) return { name: "topics" };
  const { tournamentId } = route.params;
  return route.query.matchId
    ? { name: "match-view", params: { tournamentId, matchId: route.query.matchId } }
    : { name: "tournament-view", params: { tournamentId }, query: { tab: "brought-topics" } };
});

// The topic as last loaded or saved; null on /topics/new
const topic = ref(null);

// A topic the current user co-authors but doesn't own: only its owner may change it
const isCoAuthoredTopic = computed(() => !isTournamentTopic.value && !!topic.value && !topic.value.isOwner);
// Someone else's topic, so Delete isn't the current user's to use
const isOthersTopic = computed(() => isTournamentTopic.value || isCoAuthoredTopic.value);

// Only the owner brings a topic to tournaments, so co-authors and tournament viewers don't see where it went
const showTournaments = computed(() => isEditMode.value && !isOthersTopic.value && !!topic.value);

// Someone else's topic can't be changed at all
const readOnly = computed(() => isOthersTopic.value);
// A played topic, or one a tournament locks, has its content locked and can't be deleted, but its owner can still
// change its authors (ADR-0017)
const isContentLocked = computed(() => isEditMode.value && !!topic.value?.isContentLocked);
const contentReadOnly = computed(() => readOnly.value || isContentLocked.value);
// The tournaments that lock it that the current user takes part in
const lockingTournaments = computed(() => topic.value?.lockingTournaments ?? []);

// What follows each locking tournament's title in a list of them: "A, B and C"
const listSeparator = (index) => {
  const remaining = lockingTournaments.value.length - 1 - index;
  if (remaining === 0) return "";
  return remaining === 1 ? " and " : ", ";
};

const deleteLockedHint = computed(() => {
  if (topic.value?.isPlayed) return "Played topics can't be deleted.";
  if (lockingTournaments.value.length === 0) return "Its content is locked in a tournament, so it can't be deleted.";
  const titles = lockingTournaments.value.map((tournament, index) => `"${tournament.title}"${listSeparator(index)}`);
  return `Its content is locked in ${titles.join("")}, so it can't be deleted.`;
});

const pageTitle = computed(() => {
  if (readOnly.value) return "View Topic";
  return isEditMode.value ? "Edit Topic" : "Create New Topic";
});

const createEmptyFormData = () => ({
  title: "",
  description: "",
});

const formData = ref(createEmptyFormData());

const formStatus = ref("idle"); // idle | loading | error
const generalError = ref(null);
const isLoading = ref(false);
const isDeleting = ref(false);
const questionErrors = ref({});
const formRef = ref(null);

const DEFAULT_QUESTION_COUNT = 5;
const DEFAULT_COST_STEP = 10;

const defaultCost = (questionNumber) => Math.min(questionNumber * DEFAULT_COST_STEP, LIMITS.topics.questionCostMax);

const createEmptyQuestion = (questionNumber) => ({
  id: null,
  questionNumber,
  cost: defaultCost(questionNumber),
  text: "",
  answer: "",
  comment: "",
});

const createEmptyQuestions = () =>
  Array.from({ length: DEFAULT_QUESTION_COUNT }, (_, index) => createEmptyQuestion(index + 1));

const questions = ref(createEmptyQuestions());

// The people who wrote the topic, as `{ username }`, in the order sent to the server. The owner is one of them only
// when they wrote it too: a new topic starts with them, and they can remove and re-add themselves (ADR-0006)
const authors = ref([]);
const newAuthorUsername = ref("");
const addAuthorError = ref(null);
const authorErrors = ref({}); // author index -> message
const authorListError = ref(null); // the server's error about the list as a whole, such as too many authors

const clearAuthorErrors = () => {
  authorErrors.value = {};
  authorListError.value = null;
};

const canAddAuthor = computed(() => authors.value.length < LIMITS.topics.authorsMax);

const ownerUsername = computed(
  () => topic.value?.authors.find((author) => author.isOwner)?.username ?? authStore.userName,
);

const createInitialAuthors = () => (authStore.userName ? [{ username: authStore.userName }] : []);

const isListed = (username) => authors.value.some((author) => sameUsername(author.username, username));

const ownerIsListed = computed(() => isListed(ownerUsername.value));

// Listed by username, which is also how the server orders them
const authorRows = computed(() =>
  authors.value.map((author, index) => ({ username: author.username, authorIndex: index })).sort(byUsername),
);

// Whom the friend picker doesn't suggest
const addedUsernames = computed(() => authors.value.map((author) => author.username));

const pushAuthor = (username) => {
  authors.value.push({ username });
  clearAuthorErrors();
  addAuthorError.value = null;
};

// The picker already leaves out the listed authors
const pickAuthor = (friend) => {
  if (canAddAuthor.value) pushAuthor(friend.username);
};

const addOwner = () => {
  if (canAddAuthor.value && !ownerIsListed.value) pushAuthor(ownerUsername.value);
};

// Enter in the picker's box picks a friend or does nothing; it doesn't save the topic
const keepPickerFromSubmitting = (event) => {
  if (event.target.getAttribute("role") === "combobox") event.preventDefault();
};

// Only local checks; the server checks that the account exists on Save
const addAuthorByUsername = () => {
  if (!canAddAuthor.value) return;
  const username = newAuthorUsername.value.trim();

  if (!username) {
    addAuthorError.value = "Username is required.";
  } else if (isListed(username)) {
    addAuthorError.value = "This account is already in the list.";
  } else {
    pushAuthor(username);
    newAuthorUsername.value = "";
  }
};

const removeAuthor = (index) => {
  authors.value.splice(index, 1);
  clearAuthorErrors();
};

watch(newAuthorUsername, () => {
  addAuthorError.value = null;
});

// Authors compare as a set, so removing someone and adding them back isn't a change
const serializeState = () =>
  JSON.stringify({
    formData: formData.value,
    questions: questions.value,
    authors: authors.value.map((author) => author.username.toLowerCase()).sort(),
  });

// The state as last loaded or saved, to compare the current state against
const savedState = ref(serializeState());
const isDirty = computed(() => serializeState() !== savedState.value);

const markClean = () => {
  savedState.value = serializeState();
};

useUnsavedChangesGuard(isDirty);

const canAddQuestion = computed(() => questions.value.length < LIMITS.topics.questionsMax);
const canRemoveQuestion = computed(() => questions.value.length > LIMITS.topics.questionsMin);

const renumberQuestions = () => {
  questions.value.forEach((question, index) => {
    question.questionNumber = index + 1;
  });
};

const addQuestion = () => {
  if (!canAddQuestion.value) return;
  questions.value.push(createEmptyQuestion(questions.value.length + 1));
  questionErrors.value = {};
};

const removeQuestion = (index) => {
  if (!canRemoveQuestion.value) return;
  questions.value.splice(index, 1);
  renumberQuestions();
  questionErrors.value = {};
};

const isFormProcessing = computed(() => formStatus.value === "loading");
const isBusy = computed(() => isFormProcessing.value || isDeleting.value);
// Locked while saving too, since a successful save repopulates the form from the response
const contentDisabled = computed(() => contentReadOnly.value || isBusy.value);

const validateCostField = (value, fieldName) => {
  const { questionCostMin, questionCostMax } = LIMITS.topics;
  if (value === null || value === undefined || value === "") {
    return `${fieldName} is required.`;
  }
  if (value < questionCostMin) {
    return `${fieldName} must be at least ${questionCostMin}.`;
  }
  if (value > questionCostMax) {
    return `${fieldName} must be at most ${questionCostMax}.`;
  }
  return null;
};

// The server trims text before checking its length, so count the trimmed text too
const lengthError = (fieldName, value, max) => {
  const length = value?.trim().length ?? 0;
  return length > max ? `${fieldName} can be at most ${max} characters (currently ${length}).` : null;
};

const validateQuestion = (question) => {
  const { questionTextLengthMax, answerLengthMax, commentLengthMax } = LIMITS.topics;
  const errors = {
    text: question.text?.trim()
      ? lengthError("Question", question.text, questionTextLengthMax)
      : "Question is required.",
    answer: question.answer?.trim() ? lengthError("Answer", question.answer, answerLengthMax) : "Answer is required.",
    comment: lengthError("Comment", question.comment, commentLengthMax),
    cost: validateCostField(question.cost, "Cost"),
  };

  return Object.fromEntries(Object.entries(errors).filter(([, message]) => message));
};

const totalCost = computed(() => questions.value.reduce((sum, q) => sum + (Number(q.cost) || 0), 0));

const totalCostError = computed(() =>
  totalCost.value > LIMITS.topics.questionsCostTotalMax
    ? `The total cost of the questions cannot be more than ${LIMITS.topics.questionsCostTotalMax} (currently ${totalCost.value}).`
    : null,
);

const questionCountError = computed(() =>
  questions.value.length > LIMITS.topics.questionsMax
    ? `A topic can have at most ${LIMITS.topics.questionsMax} questions (currently ${questions.value.length}).`
    : null,
);

const validateAllQuestions = () => {
  const allErrors = {};
  let hasAnyError = !!totalCostError.value || !!questionCountError.value;

  questions.value.forEach((q, index) => {
    const errors = validateQuestion(q, index);
    if (Object.keys(errors).length > 0) {
      allErrors[index] = errors;
      hasAnyError = true;
    }
  });

  questionErrors.value = allErrors;
  return !hasAnyError;
};

const getFieldError = (index, field) => {
  return questionErrors.value[index]?.[field] || null;
};

// Question cells validate eagerly, like the VeeFields (see `eager()`): first when the user leaves
// the cell, then on every change while the cell is invalid
const validateCell = (index, field) => {
  const question = questions.value[index];
  if (!question) return;

  const message = validateQuestion(question)[field];
  const rowErrors = { ...questionErrors.value[index] };
  if (message) {
    rowErrors[field] = message;
  } else {
    delete rowErrors[field];
  }
  questionErrors.value = { ...questionErrors.value, [index]: rowErrors };
};

// Deferred because InputNumber emits `blur` before the value it commits on blur
const onCellBlur = (index, field) => queueMicrotask(() => validateCell(index, field));

const onCellUpdate = (index, field, value) => {
  questions.value[index][field] = value;
  if (hasFieldError(index, field)) validateCell(index, field);
};

const SERVER_QUESTION_FIELD = /^questions\[(\d+)\]\.(cost|text|answer|comment)$/;

// Server errors for the table's cells, in the shape validateAllQuestions produces
const toQuestionErrors = (errors = {}) => {
  const byIndex = {};
  for (const [field, messages] of Object.entries(errors)) {
    const match = SERVER_QUESTION_FIELD.exec(field);
    if (!match) continue;
    const [, index, name] = match;
    byIndex[index] = { ...byIndex[index], [name]: messages.join(" ") };
  }
  return byIndex;
};

const SERVER_AUTHOR_FIELD = /^authors\[(\d+)\]\.username$/;

// Server errors for the author rows, keyed by the index in the sent list
const toAuthorErrors = (errors = {}) => {
  const byIndex = {};
  for (const [field, messages] of Object.entries(errors)) {
    const match = SERVER_AUTHOR_FIELD.exec(field);
    if (match) byIndex[match[1]] = messages.join(" ");
  }
  return byIndex;
};

const hasFieldError = (index, field) => {
  return !!getFieldError(index, field);
};

// Shows the saved topic, or the empty form when `savedTopic` is null, and marks it clean
const applyTopic = (savedTopic) => {
  topic.value = savedTopic;

  formData.value = savedTopic
    ? {
        title: savedTopic.title,
        description: savedTopic.description || "",
      }
    : createEmptyFormData();

  questions.value =
    savedTopic?.questions?.length > 0
      ? savedTopic.questions.map((q) => ({
          id: q.id,
          questionNumber: q.questionNumber,
          cost: q.cost,
          text: q.text,
          answer: q.answer,
          comment: q.comment || "",
        }))
      : createEmptyQuestions();

  authors.value = savedTopic
    ? savedTopic.authors.filter((author) => author.isAuthor).map((author) => ({ username: author.username }))
    : createInitialAuthors();

  formStatus.value = "idle";
  generalError.value = null;
  questionErrors.value = {};
  clearAuthorErrors();
  newAuthorUsername.value = "";
  addAuthorError.value = null;
  markClean();
};

const loadTopic = async () => {
  if (!isEditMode.value) {
    applyTopic(null);
    return;
  }

  // Already shown, for example right after creating it
  if (topic.value?.id === topicId.value) return;

  isLoading.value = true;
  try {
    const result = isTournamentTopic.value
      ? await tournamentTopicsService.getTournamentTopic(route.params.tournamentId, topicId.value)
      : await topicService.getTopicById(topicId.value);
    if (result.success) {
      applyTopic(result.data);
    } else {
      notify.error("Load Failed", result.message);
      router.push(backRoute.value);
    }
  } catch (error) {
    console.error("Error fetching topic:", error);
    notify.error("Load Failed", "Could not load the topic. Please try again.");
    router.push(backRoute.value);
  } finally {
    isLoading.value = false;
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
  if (contentReadOnly.value || !event.clipboardData) return;

  const rows = parseClipboardTable(event.clipboardData, { keepBlankRows: true });
  const [pasted] = parseTopicBlocks(rows).topics;
  // Not a topic, such as plain text pasted into the title, so let the browser paste it
  if (!pasted) return;
  event.preventDefault();

  formData.value.title = pasted.title;
  formData.value.description = pasted.description ?? "";
  // Keeps the ids of the rows the pasted questions land on
  questions.value = pasted.questions.map((question, index) => ({
    ...question,
    id: questions.value[index]?.id || null,
    comment: question.comment ?? "",
  }));
  questionErrors.value = {};

  notify.success("Topic pasted", "The title, description and questions were pasted from the clipboard.");
};

const onInvalidSubmit = () => {
  // Also validate questions when VeeValidate's validation fails
  validateAllQuestions();
  focusFirstInvalid(formRef.value?.$el);
};

const onSubmit = async (values, { setErrors }) => {
  if (!validateAllQuestions()) {
    generalError.value = null;
    await focusFirstInvalid(formRef.value?.$el);
    return;
  }

  formStatus.value = "loading";
  generalError.value = null;

  try {
    const questionsToSend = questions.value.map((q) => ({
      ...(q.id && { id: q.id }),
      questionNumber: q.questionNumber,
      cost: q.cost,
      text: q.text.trim(),
      answer: q.answer.trim(),
      comment: q.comment?.trim() || null,
    }));

    const topicData = {
      title: values.title,
      description: formData.value.description?.trim() || null,
      questions: questionsToSend,
      authors: authors.value.map((author) => ({ username: author.username })),
    };

    const isCreating = !isEditMode.value;
    const result = isCreating
      ? await topicService.createTopic(topicData)
      : await topicService.updateTopic(topicId.value, topicData);

    if (result.success) {
      // Repopulate from the response, so new questions get their ids and the next save keeps them
      applyTopic(result.data);
      const verb = isCreating ? "created" : "updated";
      notify.success(`Topic ${verb}`, `"${result.data.title}" was ${verb}.`);
      if (isCreating) {
        await router.replace({ name: "topic-edit", params: { id: result.data.id } });
      }
    } else {
      const fieldsShown = Object.keys(result.errors ?? {}).filter(
        (field) => SERVER_QUESTION_FIELD.test(field) || SERVER_AUTHOR_FIELD.test(field),
      );
      formStatus.value = "error";
      generalError.value = toFormFailure(result, [...TOPIC_FIELDS, "authors", ...fieldsShown]).banner;
      setErrors(toFormErrors(result.errors, TOPIC_FIELDS));
      questionErrors.value = toQuestionErrors(result.errors);
      authorErrors.value = toAuthorErrors(result.errors);
      authorListError.value = result.errors?.authors?.join(" ") || null;
      await focusFirstInvalid(formRef.value?.$el);
    }
  } catch {
    formStatus.value = "error";
    generalError.value = "An unexpected error occurred. Please try again.";
  }
};

const handleDelete = () => {
  const { id, title } = topic.value;

  confirm.require({
    message: `Are you sure you want to delete "${title}"?`,
    header: "Delete Topic",
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Delete", severity: "danger" },
    accept: async () => {
      isDeleting.value = true;
      const result = await topicService.deleteTopic(id);
      isDeleting.value = false;

      if (result.success) {
        // Unsaved edits of a deleted topic aren't worth a leave prompt
        markClean();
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
  <main class="container mx-auto px-4 py-8 max-w-8/10">
    <!-- Page Header -->
    <div class="mb-8">
      <h1 class="text-3xl font-bold text-gray-900 dark:text-gray-100">
        {{ pageTitle }}
      </h1>
    </div>

    <Message v-if="isTournamentTopic && !isLoading" severity="info" class="mb-8">
      You're viewing this topic as part of the tournament, so it can't be changed here.
    </Message>
    <Message v-else-if="isCoAuthoredTopic && !isLoading" severity="info" class="mb-8">
      You're a co-author of this topic, so only its owner, {{ ownerUsername }}, can change or delete it.
    </Message>
    <Message v-else-if="isContentLocked && !isLoading" severity="info" class="mb-8">
      <template v-if="topic.isPlayed">This topic has been played, so only its authors can be changed.</template>
      <template v-else-if="lockingTournaments.length === 0">
        This topic's content is locked in a tournament you don't take part in, so only its authors can be changed.
      </template>
      <template v-else>
        This topic's content is locked in {{ lockingTournaments.length === 1 ? "the tournament" : "the tournaments" }}
        <template v-for="(tournament, index) in lockingTournaments" :key="tournament.id"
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
    <div v-if="isLoading" class="text-center py-12">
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
          v-if="!contentReadOnly"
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
              v-model="formData.title"
              v-slot="slot"
            >
              <InputText
                v-bind="eager(slot)"
                id="title"
                class="w-full"
                placeholder="Enter topic title"
                :disabled="contentDisabled"
              />
            </VeeField>
            <ErrorMessage name="title" v-slot="{ message }">
              <Message severity="error" variant="simple">{{ message }}</Message>
            </ErrorMessage>
          </div>

          <!-- Description -->
          <div class="flex flex-col gap-2 md:col-span-2">
            <label for="description" class="font-semibold text-gray-700 dark:text-gray-300">Description</label>
            <VeeField
              name="description"
              label="Description"
              :rules="`max:${LIMITS.topics.descriptionLengthMax}`"
              v-model="formData.description"
              v-slot="slot"
            >
              <TextareaField
                v-bind="eager(slot)"
                id="description"
                rows="3"
                class="w-full"
                placeholder="Enter topic description (optional)"
                :read-only="contentReadOnly"
                :disabled="contentDisabled"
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
          :value="questions"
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
                  @update:model-value="(value) => onCellUpdate(index, 'cost', value)"
                  @blur="onCellBlur(index, 'cost')"
                  class="w-full"
                  :inputClass="['w-full text-center', hasFieldError(index, 'cost') ? 'p-invalid' : '']"
                  :invalid="hasFieldError(index, 'cost')"
                  :disabled="contentDisabled"
                />
                <small v-if="hasFieldError(index, 'cost')" class="text-red-500 text-xs">
                  {{ getFieldError(index, "cost") }}
                </small>
              </div>
            </template>
          </Column>

          <Column field="text" header="Question *" style="min-width: 300px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <TextareaField
                  :model-value="data.text"
                  @update:model-value="(value) => onCellUpdate(index, 'text', value)"
                  @blur="onCellBlur(index, 'text')"
                  class="w-full"
                  :class="{ 'p-invalid': hasFieldError(index, 'text') }"
                  placeholder="Enter question"
                  rows="3"
                  autoResize
                  :invalid="hasFieldError(index, 'text')"
                  :read-only="contentReadOnly"
                  :disabled="contentDisabled"
                />
                <small v-if="hasFieldError(index, 'text')" class="text-red-500 text-xs">
                  {{ getFieldError(index, "text") }}
                </small>
              </div>
            </template>
          </Column>

          <Column field="answer" header="Answer *" style="min-width: 200px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <TextareaField
                  :model-value="data.answer"
                  @update:model-value="(value) => onCellUpdate(index, 'answer', value)"
                  @blur="onCellBlur(index, 'answer')"
                  class="w-full"
                  :class="{ 'p-invalid': hasFieldError(index, 'answer') }"
                  placeholder="Enter answer"
                  rows="3"
                  autoResize
                  :invalid="hasFieldError(index, 'answer')"
                  :read-only="contentReadOnly"
                  :disabled="contentDisabled"
                />
                <small v-if="hasFieldError(index, 'answer')" class="text-red-500 text-xs">
                  {{ getFieldError(index, "answer") }}
                </small>
              </div>
            </template>
          </Column>

          <Column field="comment" header="Comment" style="min-width: 200px">
            <template #body="{ data, index }">
              <div class="flex flex-col gap-1">
                <TextareaField
                  :model-value="data.comment"
                  @update:model-value="(value) => onCellUpdate(index, 'comment', value)"
                  @blur="onCellBlur(index, 'comment')"
                  class="w-full"
                  :class="{ 'p-invalid': hasFieldError(index, 'comment') }"
                  placeholder="Optional comment"
                  rows="3"
                  autoResize
                  :invalid="hasFieldError(index, 'comment')"
                  :read-only="contentReadOnly"
                  :disabled="contentDisabled"
                />
                <small v-if="hasFieldError(index, 'comment')" class="text-red-500 text-xs">
                  {{ getFieldError(index, "comment") }}
                </small>
              </div>
            </template>
          </Column>

          <Column v-if="!contentReadOnly" style="width: 60px" class="text-center">
            <template #body="{ index }">
              <Button
                type="button"
                icon="pi pi-trash"
                severity="danger"
                text
                rounded
                aria-label="Remove question"
                :disabled="!canRemoveQuestion || isBusy"
                @click="removeQuestion(index)"
              />
            </template>
          </Column>
        </DataTable>

        <div class="flex items-center justify-between mt-4">
          <Button
            v-if="!contentReadOnly"
            type="button"
            label="Add Question"
            icon="pi pi-plus"
            outlined
            :disabled="!canAddQuestion || isBusy"
            @click="addQuestion"
          />
          <span class="ml-auto text-sm text-gray-500 dark:text-gray-400">
            <span :class="{ 'text-red-500 font-medium': questionCountError }">
              {{ questions.length }} / {{ LIMITS.topics.questionsMax }} questions
            </span>
            ·
            <span :class="{ 'text-red-500 font-medium': totalCostError }">
              total cost {{ totalCost }} / {{ LIMITS.topics.questionsCostTotalMax }}
            </span>
          </span>
        </div>
        <Message v-if="questionCountError && !contentReadOnly" severity="error" variant="simple" class="mt-2">
          {{ questionCountError }}
        </Message>
        <Message v-if="totalCostError && !contentReadOnly" severity="error" variant="simple" class="mt-2">
          {{ totalCostError }}
        </Message>
      </div>

      <!-- Authors, with the topic's tournaments beside them on wide screens -->
      <div class="grid grid-cols-1 gap-8 items-start" :class="{ 'xl:grid-cols-2': showTournaments }">
        <!-- Authors Card -->
        <div class="bg-white dark:bg-gray-800 rounded-xl shadow-md p-6">
          <h2 class="text-xl font-semibold text-gray-900 dark:text-gray-100 flex items-center gap-2 mb-6">
            <i class="pi pi-users text-blue-500"></i>
            Authors
          </h2>

          <div v-if="!readOnly" class="flex flex-col gap-3 mb-4">
            <div class="flex gap-2">
              <div class="flex-1" @keydown.enter="keepPickerFromSubmitting">
                <FriendPicker
                  :exclude-usernames="addedUsernames"
                  :disabled="isBusy || !canAddAuthor"
                  @pick="pickAuthor"
                />
              </div>
              <Button
                v-if="!ownerIsListed"
                type="button"
                label="Add me"
                icon="pi pi-user-plus"
                outlined
                class="self-start"
                :disabled="isBusy || !canAddAuthor"
                @click="addOwner"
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
                    v-model="newAuthorUsername"
                    placeholder="Username"
                    class="w-full"
                    :invalid="!!addAuthorError"
                    :disabled="isBusy || !canAddAuthor"
                    @keydown.enter.prevent="addAuthorByUsername"
                  />
                  <Message v-if="addAuthorError" severity="error" variant="simple">{{ addAuthorError }}</Message>
                </div>
                <Button
                  type="button"
                  label="Add"
                  icon="pi pi-plus"
                  outlined
                  class="self-start"
                  :disabled="isBusy || !canAddAuthor"
                  @click="addAuthorByUsername"
                />
              </div>
            </div>

            <Message v-if="!canAddAuthor" severity="secondary" variant="simple" size="small">
              {{ AUTHORS_MAX_HINT }}
            </Message>
          </div>

          <Message v-if="authorListError" severity="error" variant="simple" class="mb-4">
            {{ authorListError }}
          </Message>

          <DataTable :value="authorRows" dataKey="username" stripedRows>
            <template #empty>
              <span class="text-gray-500 dark:text-gray-400">No authors listed.</span>
            </template>

            <Column header="Username">
              <template #body="{ data }">
                <div class="flex flex-col gap-1">
                  <span
                    :tabindex="authorErrors[data.authorIndex] ? -1 : undefined"
                    :aria-invalid="authorErrors[data.authorIndex] ? 'true' : undefined"
                  >
                    {{ data.username }}
                  </span>
                  <small v-if="authorErrors[data.authorIndex]" class="text-red-500 text-xs">
                    {{ authorErrors[data.authorIndex] }}
                  </small>
                </div>
              </template>
            </Column>

            <Column v-if="!readOnly" style="width: 60px" class="text-center">
              <template #body="{ data }">
                <Button
                  type="button"
                  icon="pi pi-trash"
                  severity="danger"
                  text
                  rounded
                  aria-label="Remove author"
                  :disabled="isBusy"
                  @click="removeAuthor(data.authorIndex)"
                />
              </template>
            </Column>
          </DataTable>
        </div>

        <!-- Tournaments Card -->
        <div v-if="showTournaments" class="bg-white dark:bg-gray-800 rounded-xl shadow-md p-6">
          <h2 class="text-xl font-semibold text-gray-900 dark:text-gray-100 flex items-center gap-2 mb-6">
            <i class="pi pi-trophy text-blue-500"></i>
            Tournaments
          </h2>

          <TournamentsTable :tournaments="topic.tournaments" />
        </div>
      </div>

      <!-- Status Messages -->
      <div v-if="formStatus === 'loading'" class="mb-4">
        <Message severity="info">{{ isEditMode ? "Updating" : "Creating" }} the topic, please wait.</Message>
      </div>
      <div v-if="formStatus === 'error' && generalError" class="mb-4">
        <Message severity="error">{{ generalError }}</Message>
      </div>

      <!-- Action Buttons -->
      <div class="flex items-center gap-4 pt-4">
        <!-- The span shows the tooltip, since a disabled button gets no mouse events -->
        <span
          v-if="isEditMode && !isOthersTopic"
          v-tooltip.top="{ value: deleteLockedHint, disabled: !isContentLocked }"
        >
          <Button
            type="button"
            label="Delete Topic"
            icon="pi pi-trash"
            severity="danger"
            outlined
            :disabled="isContentLocked || isBusy"
            :loading="isDeleting"
            @click="handleDelete"
          />
        </span>
        <div class="ml-auto flex gap-4">
          <RouterLink :to="backRoute" custom v-slot="{ navigate }">
            <Button
              type="button"
              :label="readOnly ? 'Back' : 'Cancel'"
              severity="secondary"
              outlined
              :icon="readOnly ? 'pi pi-arrow-left' : 'pi pi-times'"
              @click="navigate"
              :disabled="isBusy"
            />
          </RouterLink>
          <Button
            v-if="!readOnly"
            type="submit"
            :label="isEditMode ? 'Save Changes' : 'Create Topic'"
            icon="pi pi-check"
            :disabled="isBusy"
            :loading="isFormProcessing"
          />
        </div>
      </div>
    </VeeForm>
  </main>
</template>

<style scoped></style>
