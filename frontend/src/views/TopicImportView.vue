<script setup>
import LinkifiedText from "@/components/LinkifiedText.vue";
import { LIMITS } from "@/domain/limits.js";
import { parseClipboardTable } from "@/utils/clipboard-parser.js";
import { useNotify } from "@/utils/notify.js";
import { useUnsavedChangesGuard } from "@/utils/unsaved-changes.js";
import { useTopicImportViewModel } from "@/view-models/topic-import/use-topic-import-view-model.js";
import Button from "primevue/button";
import Checkbox from "primevue/checkbox";
import Column from "primevue/column";
import DataTable from "primevue/datatable";
import Message from "primevue/message";
import Tag from "primevue/tag";
import { computed, reactive } from "vue";
import { useRouter } from "vue-router";

const router = useRouter();
const notify = useNotify();

const LIMIT_MESSAGE = `At most ${LIMITS.topics.importMax} topics per import.`;

const vm = reactive(useTopicImportViewModel());

useUnsavedChangesGuard(() => vm.isDirty);

const plural = (count, word) => `${count} ${count === 1 ? word : `${word}s`}`;

const summary = computed(() => {
  if (!vm.preview) return null;

  const { skippedCount } = vm.preview;
  if (vm.topics.length === 0 && skippedCount === 0) {
    return "Nothing to import was found in the pasted cells.";
  }

  const validCount = vm.validTopics.length;
  const invalidCount = vm.topics.length - validCount;
  return (
    `Found ${plural(vm.topics.length, "topic")}: ${validCount} valid, ${invalidCount} with errors. ` +
    `Skipped ${plural(skippedCount, "empty topic")}.`
  );
});

// Highlights valid topics that aren't standard; `!` beats PrimeVue's own row colors
const rowClass = (topic) => (vm.isValid(topic) && !topic.isStandard ? "bg-amber-100! dark:bg-amber-900/40!" : "");

const handlePaste = (event) => {
  if (vm.isImporting || !event.clipboardData) return;
  event.preventDefault();

  const rows = parseClipboardTable(event.clipboardData, { keepBlankRows: true });
  vm.applyPastedRows(rows);
};

// The field only exists to receive pastes (and to bring up the keyboard and Paste menu on touch devices), so typing is dropped
const discardTyping = (event) => {
  event.target.value = "";
};

const importSelected = async () => {
  const result = await vm.importSelected();
  if (!result) return;

  if (result.success) {
    notify.success("Topics imported", `Imported ${plural(result.data.count, "topic")}.`);
    router.push({ name: "topics" });
  }
};
</script>

<template>
  <main class="container mx-auto px-4 py-8">
    <h1 class="text-3xl mb-6">Import Topics</h1>

    <div class="flex flex-col gap-2 mb-6">
      <textarea
        rows="3"
        aria-label="Paste topics from Google Sheets"
        aria-describedby="paste-hint"
        placeholder="Paste topics from Google Sheets here"
        autocomplete="off"
        autocorrect="off"
        autocapitalize="off"
        spellcheck="false"
        :disabled="vm.isImporting"
        class="w-full resize-none rounded-xl border-2 border-dashed border-gray-300 dark:border-gray-600 bg-transparent p-8 text-center text-gray-600 dark:text-gray-300 placeholder:text-gray-500 dark:placeholder:text-gray-400 focus:outline-none focus:border-blue-500 focus:bg-blue-50 dark:focus:bg-blue-900/20"
        @paste="handlePaste"
        @input="discardTyping"
      ></textarea>
      <p id="paste-hint" class="text-sm text-gray-500 dark:text-gray-400">
        Copy whole topics: a title row, a header row (column A can hold the topic's description), then one row per
        question with Cost, Question, Answer and Comment in columns A–D, and a blank row between topics.
      </p>
    </div>

    <template v-if="vm.preview">
      <Message :severity="vm.topics.length > 0 ? 'info' : 'warn'" class="mb-4">{{ summary }}</Message>
      <Message v-if="vm.showLimitMessage" severity="warn" class="mb-4">{{ LIMIT_MESSAGE }}</Message>
      <Message v-if="vm.formError" severity="error" class="mb-4">{{ vm.formError }}</Message>

      <DataTable
        v-if="vm.topics.length > 0"
        v-model:expandedRows="vm.expandedRows"
        :value="vm.topics"
        :rowClass="rowClass"
        dataKey="id"
        class="mb-6"
        stripedRows
      >
        <Column style="width: 3rem">
          <template #header>
            <Checkbox
              :modelValue="vm.allTicked"
              :indeterminate="vm.someTicked"
              binary
              aria-label="Select all valid topics"
              :disabled="vm.validTopics.length === 0 || vm.isImporting"
              @update:modelValue="vm.setAllTicked"
            />
          </template>
          <template #body="{ data }">
            <Checkbox
              :modelValue="vm.isTicked(data)"
              binary
              :aria-label="`Import ${data.title || 'this topic'}`"
              :disabled="!vm.canTick(data) || vm.isImporting"
              @update:modelValue="(ticked) => vm.setTicked(data, ticked)"
            />
          </template>
        </Column>
        <Column expander style="width: 3rem" />
        <Column header="Title">
          <template #body="{ data }">
            <span v-if="data.title">{{ data.title }}</span>
            <span v-else class="text-gray-400 italic">No title</span>
          </template>
        </Column>
        <Column header="Questions" style="width: 7rem">
          <template #body="{ data }">{{ data.questions.length }}</template>
        </Column>
        <Column field="totalCost" header="Total cost" style="width: 7rem" />
        <Column header="Status">
          <template #body="{ data }">
            <div class="flex flex-col gap-1">
              <Tag
                v-if="vm.isValid(data) && !vm.serverErrors[data.id]"
                value="Valid"
                severity="success"
                class="self-start"
              />
              <Message
                v-for="(message, index) in [...data.errors, ...(vm.serverErrors[data.id] ?? [])]"
                :key="index"
                severity="error"
                variant="simple"
                size="small"
              >
                {{ message }}
              </Message>
            </div>
          </template>
        </Column>

        <template #expansion="{ data }">
          <div class="flex flex-col gap-3 p-2">
            <p class="text-sm">
              <span class="font-semibold">Description:</span>
              <LinkifiedText v-if="data.description" :text="data.description" class="ml-1" />
              <span v-else class="text-gray-400 italic"> none</span>
            </p>
            <DataTable :value="data.questions" dataKey="questionNumber" size="small">
              <Column field="questionNumber" header="#" style="width: 3rem" />
              <Column header="Cost" style="width: 5rem">
                <template #body="{ data: question }">{{ question.cost ?? "—" }}</template>
              </Column>
              <Column header="Question">
                <template #body="{ data: question }">
                  <LinkifiedText :text="question.text" />
                </template>
              </Column>
              <Column header="Answer">
                <template #body="{ data: question }">
                  <LinkifiedText :text="question.answer" />
                </template>
              </Column>
              <Column header="Comment">
                <template #body="{ data: question }">
                  <LinkifiedText :text="question.comment" />
                </template>
              </Column>
            </DataTable>
          </div>
        </template>
      </DataTable>

      <div v-if="vm.topics.length > 0" class="flex items-center gap-3 mb-6">
        <Checkbox v-model="vm.isAuthor" inputId="isAuthor" binary :disabled="vm.isImporting" />
        <label for="isAuthor" class="cursor-pointer text-gray-700 dark:text-gray-300">
          I'm an author of these topics
        </label>
      </div>

      <div class="flex items-center gap-4">
        <span v-if="vm.topics.length > 0" class="text-sm text-gray-500 dark:text-gray-400">
          {{ vm.tickedCount }} of {{ vm.validTopics.length }} valid topics selected
        </span>
        <div class="ml-auto flex gap-4">
          <Button
            type="button"
            label="Clear"
            icon="pi pi-times"
            severity="secondary"
            outlined
            :disabled="vm.isImporting"
            @click="vm.clear"
          />
          <Button
            v-if="vm.topics.length > 0"
            type="button"
            label="Import selected"
            icon="pi pi-check"
            :disabled="vm.tickedCount === 0 || vm.isImporting"
            :loading="vm.isImporting"
            @click="importSelected"
          />
        </div>
      </div>
    </template>
  </main>
</template>
