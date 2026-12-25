<script setup>
import RowMoveButtons from "@/components/RowMoveButtons.vue";
import { FIRST_PAGE, PAGE_SIZES } from "@/composables/use-list-query.js";
import { formatDateTime } from "@/utils/date.js";
import Button from "primevue/button";
import Column from "primevue/column";
import DataTable from "primevue/datatable";
import Tag from "primevue/tag";
import { computed } from "vue";
import { RouterLink, useRouter } from "vue-router";

const props = defineProps({
  // Topic rows, or empty-slot rows ({ key, isEmptySlot: true }) in reorder mode. A row can carry its own `position`
  // for the # column, `isHidden: true` for a topic the user may not see, which shows no title and doesn't open, and
  // `unremovableReason` for a row that can't be removed, such as a tournament topic Played in that tournament,
  // shown on its lock icon.
  topics: {
    type: Array,
    required: true,
  },
  loading: {
    type: Boolean,
    default: false,
  },
  reorderable: {
    type: Boolean,
    default: false,
  },
  removable: {
    type: Boolean,
    default: false,
  },
  showPosition: {
    type: Boolean,
    default: false,
  },
  dataKey: {
    type: String,
    default: "id",
  },
  disabled: {
    type: Boolean,
    default: false,
  },
  emptyMessage: {
    type: String,
    default: "No topics yet",
  },
  // Server paging and sorting: { page, pageSize, totalCount, sort }. Without it the table shows every row it gets.
  // `sort` is a server sort key with an optional leading `-`; undefined means the list's default order,
  // which shows no sort indicator, so removing a column's sort and the default order look the same.
  paging: {
    type: Object,
    default: undefined,
  },
  // Whether filters hide some rows, which changes the empty message
  filtered: {
    type: Boolean,
    default: false,
  },
  // Which of the optional columns to show
  columns: {
    type: Array,
    default: () => ["questionCount", "authorCount", "isAuthor", "isPlayed"],
  },
  // The route a topic row opens
  topicRoute: {
    type: Function,
    default: (topic) => ({ name: "topic-edit", params: { id: topic.topicId ?? topic.id } }),
  },
  // Groups rows into one first column, whose cell spans each run of rows with the same value: { field, header }.
  // Rows must already be in group order.
  groupBy: {
    type: Object,
    default: undefined,
  },
  // Sizes the columns by set widths instead of by their content, so they don't jump when the rows load. The title
  // takes the rest, and the table scrolls sideways on a screen too narrow to leave it any.
  fixedLayout: {
    type: Boolean,
    default: false,
  },
});

const emit = defineEmits(["reorder", "move", "remove", "page", "sort"]);

const router = useRouter();

const REORDER_CELL_CLASS = "topics-table-reorder-cell";
const GROUP_CELL_CLASS = "topics-table-group-cell";

// Empty slots aren't stored, so the ones after the last topic are lost on reload
const lastTopicIndex = computed(() => props.topics.findLastIndex((row) => !row.isEmptySlot));
const isUnsavedEmptySlot = (index) => index > lastTopicIndex.value;

const showsColumn = (column) => props.columns.includes(column);

// A fixed layout ignores a cell's min-width, so the table's own keeps room for the title
const tableClass = computed(() => (props.fixedLayout ? "table-fixed min-w-132" : undefined));
const groupColumnClass = computed(() => (props.fixedLayout ? "w-28 md:w-48" : undefined));
const titleColumnClass = computed(() => (props.fixedLayout ? "wrap-break-word" : undefined));
const optionalColumnClass = computed(() => (props.fixedLayout ? "w-24 md:w-32" : undefined));

const isOpenable = (row) => !row.isEmptySlot && !row.isHidden;

const openTopic = ({ data, originalEvent }) => {
  if (!isOpenable(data)) return;
  // Clicking the drag handle or arrows (or their cell) mustn't open the topic, nor the group cell, which spans many topics
  if (originalEvent.target.closest?.(`.${REORDER_CELL_CLASS}, .${GROUP_CELL_CLASS}`)) return;
  router.push(props.topicRoute(data));
};

const handleRowReorder = (event) => {
  if (props.disabled) return;
  emit("reorder", event.value);
};

const isPaged = computed(() => props.paging !== undefined);

// An empty page past the end of a non-empty list isn't an empty list: the view moves to the last page
const isListEmpty = computed(() => !isPaged.value || props.paging.totalCount === 0);

const sortField = computed(() => props.paging?.sort?.replace(/^-/, "") ?? null);
const sortOrder = computed(() => {
  const sort = props.paging?.sort;
  if (!sort) return null;
  return sort.startsWith("-") ? -1 : 1;
});

// PrimeVue pages are 0-based; the API's start at FIRST_PAGE
const handlePage = (event) => {
  emit("page", { page: event.page + FIRST_PAGE, pageSize: event.rows });
};

const handleSort = (event) => {
  if (!event.sortField) {
    emit("sort", { sort: undefined });
    return;
  }
  emit("sort", { sort: event.sortOrder === -1 ? `-${event.sortField}` : event.sortField });
};
</script>

<template>
  <DataTable
    :value="topics"
    :loading="loading || disabled"
    :dataKey="dataKey"
    :tableClass="tableClass"
    rowHover
    :rowClass="(data) => (isOpenable(data) ? 'cursor-pointer' : '')"
    :rowGroupMode="groupBy ? 'rowspan' : undefined"
    :groupRowsBy="groupBy?.field"
    :lazy="isPaged"
    :paginator="isPaged"
    :rows="paging?.pageSize"
    :first="isPaged ? (paging.page - FIRST_PAGE) * paging.pageSize : undefined"
    :totalRecords="paging?.totalCount"
    :rowsPerPageOptions="isPaged ? PAGE_SIZES : undefined"
    :removableSort="isPaged"
    :sortField="sortField"
    :sortOrder="sortOrder"
    @row-click="openTopic"
    @row-reorder="handleRowReorder"
    @page="handlePage"
    @sort="handleSort"
  >
    <Column
      v-if="reorderable"
      rowReorder
      style="width: 3rem"
      class="pointer-coarse:hidden"
      :bodyClass="REORDER_CELL_CLASS"
    />
    <Column
      v-if="reorderable"
      style="width: 6rem"
      class="hidden pointer-coarse:table-cell"
      :bodyClass="REORDER_CELL_CLASS"
    >
      <template #body="{ index }">
        <RowMoveButtons
          :index="index"
          :rowCount="topics.length"
          :disabled="disabled"
          @move="(offset) => emit('move', index, offset)"
        />
      </template>
    </Column>
    <Column
      v-if="groupBy"
      :field="groupBy.field"
      :header="groupBy.header"
      :class="groupColumnClass"
      :bodyClass="`${GROUP_CELL_CLASS} align-top font-semibold`"
    />
    <Column v-if="showPosition" header="#" style="width: 3rem">
      <template #body="{ data, index }">{{ data.position ?? index + 1 }}</template>
    </Column>
    <Column header="Title" :sortable="isPaged" sortField="title" :class="titleColumnClass">
      <template #body="{ data, index }">
        <div v-if="data.isEmptySlot" class="flex flex-wrap items-center gap-2">
          <Tag value="Empty slot" severity="secondary" />
          <span v-if="isUnsavedEmptySlot(index)" class="text-sm text-gray-500 dark:text-gray-400">
            Saved once a topic follows
          </span>
        </div>
        <span v-else-if="data.isHidden" class="italic text-gray-500 dark:text-gray-400">
          <i class="pi pi-lock mr-1" aria-hidden="true"></i>Hidden until played
        </span>
        <RouterLink v-else :to="topicRoute(data)" class="font-semibold hover:underline" @click.stop>
          {{ data.title }}
        </RouterLink>
      </template>
    </Column>
    <Column v-if="showsColumn('owner')" header="Owner" :class="optionalColumnClass">
      <template #body="{ data }">
        <Tag v-if="data.isOwner" value="Me" severity="contrast" />
        <span v-else>{{ data.ownerUsername }}</span>
      </template>
    </Column>
    <Column
      v-if="showsColumn('questionCount')"
      header="Questions"
      :sortable="isPaged"
      sortField="questionCount"
      :class="optionalColumnClass"
    >
      <template #body="{ data }">{{ data.questionCount }}</template>
    </Column>
    <Column v-if="showsColumn('authorCount')" header="Authors" :class="optionalColumnClass">
      <template #body="{ data }">{{ data.authorCount }}</template>
    </Column>
    <Column v-if="showsColumn('isAuthor')" header="I'm an author" :class="optionalColumnClass">
      <template #body="{ data }">
        <i v-if="data.isAuthor" class="pi pi-check" role="img" aria-label="Yes"></i>
      </template>
    </Column>
    <Column v-if="showsColumn('isPlayed')" header="Played" :class="optionalColumnClass">
      <template #body="{ data }">
        <Tag v-if="data.isPlayed" value="Played" severity="success" />
      </template>
    </Column>
    <Column v-if="isPaged" header="Created" sortable sortField="createdAt" :class="optionalColumnClass">
      <template #body="{ data }">
        {{ formatDateTime(data.createdAt) }}
      </template>
    </Column>
    <Column v-if="removable" style="width: 4rem" class="text-center">
      <template #body="{ data, index }">
        <i
          v-if="data.unremovableReason"
          class="pi pi-lock text-gray-500 dark:text-gray-400"
          role="img"
          :aria-label="data.unremovableReason"
          v-tooltip.left="data.unremovableReason"
          @click.stop
        ></i>
        <Button
          v-else
          icon="pi pi-times"
          severity="danger"
          text
          rounded
          aria-label="Remove"
          :disabled="disabled"
          @click.stop="emit('remove', index)"
        />
      </template>
    </Column>
    <template #empty>
      <template v-if="isListEmpty">
        <template v-if="filtered">No topics match these filters</template>
        <template v-else>{{ emptyMessage }}</template>
      </template>
    </template>
  </DataTable>
</template>
