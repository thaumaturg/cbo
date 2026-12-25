<script setup>
import FriendPicker from "@/components/FriendPicker.vue";
import ParticipantTopicLock from "@/components/ParticipantTopicLock.vue";
import RowMoveButtons from "@/components/RowMoveButtons.vue";
import { useDelayedSave } from "@/composables/use-delayed-save.js";
import { focusFirstInvalid } from "@/utils/focus.js";
import { useNotify } from "@/utils/notify.js";
import { roleTagSeverity, topicsMaxFor } from "@/utils/tournament.js";
import {
  roleOptions,
  useTournamentParticipantsViewModel,
} from "@/view-models/tournament-participants/use-tournament-participants-view-model.js";
import Button from "primevue/button";
import Column from "primevue/column";
import DataTable from "primevue/datatable";
import InputText from "primevue/inputtext";
import Message from "primevue/message";
import Select from "primevue/select";
import Tag from "primevue/tag";
import { useConfirm } from "primevue/useconfirm";
import { nextTick, reactive, ref, watch } from "vue";

const props = defineProps({
  tournament: {
    type: Object,
    required: true,
  },
  readOnly: {
    type: Boolean,
    default: false,
  },
  // Only Organizers and Guests can be added, removed or switched between the two: the tournament has started
  staffOnly: {
    type: Boolean,
    default: false,
  },
});

const notify = useNotify();
const confirm = useConfirm();

const vm = reactive(
  useTournamentParticipantsViewModel({
    tournament: () => props.tournament,
    readOnly: () => props.readOnly,
    staffOnly: () => props.staffOnly,
  }),
);

const PLAYED_TOPIC_REMOVE_HINT = "A round has played one of their topics, so they can't be removed.";

const addForm = ref(null);
const usernameInput = ref(null);

const topicsLabel = (participant) => `${participant.topicsCount} / ${topicsMaxFor(props.tournament, participant.role)}`;
const playedTopicsLabel = (participant) => `${participant.playedTopicsCount} / ${participant.topicsCount}`;

const notifySeedingFailure = (result) => {
  if (result && !result.success) {
    notify.error("Seeding Update Failed", result.message);
  }
};

const handleRowReorder = async (event) => notifySeedingFailure(await vm.reorderPlayers(event.value));

// Adding, removing and changing a role flush it first, because they change who the saved order has to list
const movesSave = useDelayedSave(async () => notifySeedingFailure(await vm.savePlayerMoves()));
const handleMovePlayer = (index, offset) => {
  if (vm.movePlayer(index, offset)) movesSave.schedule();
};

const handleAddParticipant = async () => {
  await movesSave.flush();
  const result = await vm.addParticipant();

  // The inputs are disabled while adding, so focus them only once they are enabled again
  if (result) await focusFirstInvalid(addForm.value);
};

// Keeps the cursor in the username box, so that several participants can be typed in a row
const handleUsernameEnter = async () => {
  await movesSave.flush();
  await vm.addParticipant();

  // Disabling the box while adding took its focus away
  await nextTick();
  usernameInput.value?.$el.focus();
  await focusFirstInvalid(addForm.value);
};

const handleRemoveParticipant = (participant) => {
  if (!vm.canRemoveParticipant(participant)) return;

  confirm.require({
    message: `Are you sure you want to remove "${participant.username}" from this tournament?`,
    header: "Remove Participant",
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Remove", severity: "danger" },
    accept: async () => {
      await movesSave.flush();
      const result = await vm.removeParticipant(participant);

      if (result.success) {
        notify.success("Participant removed", `"${participant.username}" was removed from the tournament.`);
      } else {
        notify.error("Remove Failed", result.message);
      }
    },
  });
};

const handleRoleChange = async (participant, role) => {
  await movesSave.flush();
  const result = await vm.changeRole(participant, role);
  if (!result) return;

  if (result.success) {
    const article = role === "Organizer" ? "an" : "a";
    notify.success("Role changed", `"${participant.username}" was made ${article} ${role}.`);
  } else {
    notify.error("Role Change Failed", result.message);
  }
};

const handleTopicLockChange = async (participant) => {
  const unlocking = participant.areTopicsLocked;
  const result = await vm.changeTopicLock(participant);
  if (!result) return;

  if (result.success) {
    notify.success(
      unlocking ? "Topics unlocked" : "Topics locked",
      unlocking
        ? `"${participant.username}" can change their topics. None of them can be played until they're locked again.`
        : `"${participant.username}"'s topics are locked and can be played.`,
    );
  } else {
    notify.error(unlocking ? "Unlock Topics Failed" : "Lock Topics Failed", result.message);
  }
};

// Starting the tournament changes what can be managed, so reload with the stage too
watch(
  () => [props.tournament.id, props.tournament.currentStage],
  () => vm.load(),
  { immediate: true },
);
</script>

<template>
  <div class="flex flex-col gap-6">
    <!-- Add Participant -->
    <div v-if="!readOnly" ref="addForm" class="flex flex-col gap-4">
      <Message v-if="vm.addError" severity="error">{{ vm.addError }}</Message>

      <div class="flex gap-2">
        <div class="flex-1 flex flex-col gap-3">
          <div class="flex flex-col gap-1">
            <FriendPicker
              v-model="vm.pickedFriend"
              :exclude-usernames="vm.participantUsernames"
              :invalid="!!vm.pickerError"
              :disabled="vm.isAdding"
            />
            <Message v-if="vm.pickerError" severity="error" variant="simple">
              {{ vm.pickerError }}
            </Message>
          </div>

          <div class="flex flex-col gap-1">
            <label for="newParticipantUsername" class="text-sm text-gray-600 dark:text-gray-400">
              Not on your friend list? Add by username
            </label>
            <InputText
              id="newParticipantUsername"
              ref="usernameInput"
              v-model="vm.newUsername"
              placeholder="Username"
              class="w-full"
              :invalid="!!vm.typedUsernameError"
              :disabled="vm.isAdding"
              @keyup.enter="handleUsernameEnter"
            />
            <Message v-if="vm.typedUsernameError" severity="error" variant="simple">
              {{ vm.typedUsernameError }}
            </Message>
          </div>
        </div>
        <div class="w-40 flex flex-col gap-1">
          <Select
            v-model="vm.newRole"
            :options="vm.assignableRoleOptions"
            optionLabel="label"
            optionValue="value"
            aria-label="Role"
            class="w-full"
            :invalid="!!vm.addFieldErrors.role"
            :disabled="vm.isAdding"
          />
          <Message v-if="vm.addFieldErrors.role" severity="error" variant="simple">
            {{ vm.addFieldErrors.role }}
          </Message>
        </div>
        <Button
          label="Add"
          severity="success"
          class="self-start"
          :loading="vm.isAdding"
          :disabled="!vm.usernameToAdd || vm.isAdding"
          @click="handleAddParticipant"
        />
      </div>
    </div>

    <Message v-if="vm.loadError" severity="error">{{ vm.loadError }}</Message>

    <h3 class="text-lg font-semibold">
      <template v-if="vm.loadError || (vm.isLoading && vm.participants.length === 0)">Participants</template>
      <template v-else>
        Participants ({{ vm.participants.length }} of {{ vm.participantsMax }}): {{ vm.organizerCount }} Organizers,
        {{ vm.guestCount }} Guests, {{ vm.players.length }} of {{ tournament.tournamentSize }} Players,
        {{ vm.totalTopicsCount }} Topics
        <template v-if="vm.showPlayedTopics">({{ vm.totalPlayedTopicsCount }} played)</template>
      </template>
    </h3>

    <!-- Loading State -->
    <div v-if="vm.isLoading && vm.participants.length === 0" class="text-center py-8">
      <i class="pi pi-spin pi-spinner text-3xl text-gray-400"></i>
      <p class="text-gray-500 dark:text-gray-400 mt-2">Loading participants...</p>
    </div>

    <template v-else-if="vm.participants.length > 0">
      <!-- Staff -->
      <div v-if="vm.staff.length > 0">
        <h4 class="font-semibold text-gray-900 dark:text-gray-100 mb-2">Staff</h4>
        <DataTable :value="vm.staff" dataKey="id" size="small" stripedRows :loading="vm.isLoading || vm.isChangingRole">
          <Column field="username" header="Username" />
          <Column header="Role">
            <template #body="{ data }">
              <Select
                v-if="!readOnly && data.role !== 'Creator'"
                :key="`${data.id}-${vm.roleSelectsVersion}`"
                :modelValue="data.role"
                :options="vm.assignableRoleOptions"
                optionLabel="label"
                optionValue="value"
                :aria-label="`Role of ${data.username}`"
                size="small"
                class="w-36"
                :disabled="vm.isRoleSelectDisabled"
                @update:modelValue="(role) => handleRoleChange(data, role)"
              />
              <Tag v-else :value="data.role" :severity="roleTagSeverity(data.role)" />
            </template>
          </Column>
          <Column header="Topics">
            <template #body="{ data }">{{ topicsLabel(data) }}</template>
          </Column>
          <Column v-if="vm.showPlayedTopics" header="Played">
            <template #body="{ data }">{{ playedTopicsLabel(data) }}</template>
          </Column>
          <Column v-if="vm.showTopicLocks" header="Topics lock">
            <template #body="{ data }">
              <ParticipantTopicLock
                :participant="data"
                :can-change="vm.canChangeTopicLocks"
                :loading="vm.changingTopicLockId === data.id"
                :disabled="!!vm.changingTopicLockId"
                @change="handleTopicLockChange(data)"
              />
            </template>
          </Column>
          <Column v-if="!readOnly" style="width: 4rem" class="text-center">
            <template #body="{ data }">
              <span
                v-if="data.role !== 'Creator'"
                v-tooltip.left="vm.isRemoveBlocked(data) ? PLAYED_TOPIC_REMOVE_HINT : null"
              >
                <Button
                  icon="pi pi-trash"
                  severity="danger"
                  text
                  rounded
                  aria-label="Remove participant"
                  :disabled="vm.isRemoveBlocked(data)"
                  @click="handleRemoveParticipant(data)"
                />
              </span>
            </template>
          </Column>
        </DataTable>
      </div>

      <!-- Players (Seeding) -->
      <div v-if="vm.players.length > 0">
        <div class="flex items-center justify-between mb-2">
          <h4 class="font-semibold text-gray-900 dark:text-gray-100">Players</h4>
          <span v-if="vm.canReorderPlayers" class="text-xs text-gray-500 dark:text-gray-400">
            <span class="pointer-coarse:hidden">Drag rows by the handle</span>
            <span class="hidden pointer-coarse:inline">Use the arrows</span>
            to change bracket seeding.
          </span>
        </div>

        <DataTable
          :value="vm.players"
          dataKey="id"
          size="small"
          stripedRows
          :loading="vm.isLoading || vm.isSavingSeeding || vm.isChangingRole"
          @row-reorder="handleRowReorder"
        >
          <Column v-if="vm.canReorderPlayers" rowReorder style="width: 3rem" class="pointer-coarse:hidden" />
          <Column v-if="vm.canReorderPlayers" style="width: 6rem" class="hidden pointer-coarse:table-cell">
            <template #body="{ index }">
              <RowMoveButtons
                :index="index"
                :rowCount="vm.players.length"
                @move="(offset) => handleMovePlayer(index, offset)"
              />
            </template>
          </Column>
          <Column field="seed" header="Seed" style="width: 4rem" />
          <Column field="username" header="Player" />
          <Column v-if="vm.canManagePlayers" header="Role">
            <template #body="{ data }">
              <Select
                :key="`${data.id}-${vm.roleSelectsVersion}`"
                :modelValue="data.role"
                :options="roleOptions"
                optionLabel="label"
                optionValue="value"
                :aria-label="`Role of ${data.username}`"
                size="small"
                class="w-36"
                :disabled="vm.isRoleSelectDisabled"
                @update:modelValue="(role) => handleRoleChange(data, role)"
              />
            </template>
          </Column>
          <Column header="Topics">
            <template #body="{ data }">{{ topicsLabel(data) }}</template>
          </Column>
          <Column v-if="vm.showPlayedTopics" header="Played">
            <template #body="{ data }">{{ playedTopicsLabel(data) }}</template>
          </Column>
          <Column v-if="vm.showTopicLocks" header="Topics lock">
            <template #body="{ data }">
              <ParticipantTopicLock
                :participant="data"
                :can-change="vm.canChangeTopicLocks"
                :loading="vm.changingTopicLockId === data.id"
                :disabled="!!vm.changingTopicLockId"
                @change="handleTopicLockChange(data)"
              />
            </template>
          </Column>
          <Column v-if="vm.canManagePlayers" style="width: 4rem" class="text-center">
            <template #body="{ data }">
              <Button
                icon="pi pi-trash"
                severity="danger"
                text
                rounded
                aria-label="Remove participant"
                @click="handleRemoveParticipant(data)"
              />
            </template>
          </Column>
        </DataTable>
      </div>
    </template>

    <!-- Empty State -->
    <div v-else-if="!vm.loadError" class="text-center py-8">
      <i class="pi pi-users text-4xl text-gray-400 mb-2 block"></i>
      <p class="text-gray-500 dark:text-gray-400">No participants yet</p>
    </div>
  </div>
</template>
