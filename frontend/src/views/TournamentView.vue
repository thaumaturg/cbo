<script setup>
import LinkifiedText from "@/components/LinkifiedText.vue";
import MatchSummary from "@/components/MatchSummary.vue";
import PlayoffBracketCharts from "@/components/PlayoffBracketCharts.vue";
import TournamentBroughtTopicsPanel from "@/components/TournamentBroughtTopicsPanel.vue";
import TournamentParticipantsPanel from "@/components/TournamentParticipantsPanel.vue";
import TournamentSettingsPanel from "@/components/TournamentSettingsPanel.vue";
import TournamentStagePanel from "@/components/TournamentStagePanel.vue";
import TournamentStandingsCard from "@/components/TournamentStandingsCard.vue";
import TournamentTopicsPanel from "@/components/TournamentTopicsPanel.vue";
import { matchTitle } from "@/utils/match.js";
import { useNotify } from "@/utils/notify.js";
import { stageTagSeverity } from "@/utils/tournament.js";
import { useUnsavedChangesGuard } from "@/utils/unsaved-changes.js";
import { useTournamentViewModel } from "@/view-models/tournament/use-tournament-view-model.js";
import Button from "primevue/button";
import Card from "primevue/card";
import Tab from "primevue/tab";
import TabList from "primevue/tablist";
import TabPanel from "primevue/tabpanel";
import TabPanels from "primevue/tabpanels";
import Tabs from "primevue/tabs";
import Tag from "primevue/tag";
import { useConfirm } from "primevue/useconfirm";
import { computed, nextTick, onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";

const route = useRoute();
const notify = useNotify();
const confirm = useConfirm();

const tournamentId = computed(() => route.params.tournamentId);

const vm = reactive(useTournamentViewModel({ tournamentId: () => route.params.tournamentId }));

// A link can open a tab, such as the topic page's Back to Brought Topics
const MANAGEMENT_TABS = ["participants", "my-topics", "brought-topics", "settings"];
const managementTab = ref(MANAGEMENT_TABS.includes(route.query.tab) ? route.query.tab : "participants");

const START_PLAYOFF_HINT = "Every qualification match must be finished first.";

const stageSeverity = computed(() => stageTagSeverity(vm.stage));

const endTournamentHint = computed(() => {
  if (vm.stage === "Ended") return "The tournament has already ended.";
  if (!vm.isInPlayoff) return "The tournament can end once the Playoff has started and its Final is decided.";
  return "The tournament can end once its Final is decided.";
});

const settingsPanel = ref(null);
const settingsDirty = ref(false);
const { confirmDiscard } = useUnsavedChangesGuard(settingsDirty);

const handleTabChange = async (nextTab) => {
  if (managementTab.value !== "settings" || !settingsDirty.value) {
    managementTab.value = nextTab;
    return;
  }

  // Tabs has already switched itself and only follows `value` when it changes, so send it to the
  // new tab and back to keep Settings on screen while the user decides
  managementTab.value = nextTab;
  await nextTick();
  managementTab.value = "settings";

  if (await confirmDiscard()) {
    settingsPanel.value?.reset();
    managementTab.value = nextTab;
  }
};

const notifyMatchesFailure = (matchesResult) => {
  if (matchesResult && !matchesResult.success) {
    notify.error("Matches Load Failed", matchesResult.message);
  }
};

const handleRolledBack = async (rolledBackTournament) => {
  const { matchesResult } = await vm.applyRolledBack(rolledBackTournament);
  notifyMatchesFailure(matchesResult);
};

const handleStartPlayoff = () => {
  const { title } = vm.tournament;

  confirm.require({
    message: `Are you sure you want to start the Playoff in "${title}"? The qualification places shown in Standings will be fixed, and qualification matches can no longer be edited.`,
    header: "Start Playoff",
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Start Playoff" },
    accept: async () => {
      const { result, matchesResult } = await vm.startPlayoff();

      if (result.success) {
        notify.success("Playoff started", `"${title}" is in the Playoff.`);
        notifyMatchesFailure(matchesResult);
      } else {
        notify.error("Start Playoff Failed", result.message);
      }
    },
  });
};

const handleEndTournament = () => {
  const { title } = vm.tournament;

  confirm.require({
    message: `Are you sure you want to end "${title}"? Nothing can change until it is rolled back to the Playoff.`,
    header: "End Tournament",
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "End Tournament" },
    accept: async () => {
      const { result, matchesResult } = await vm.endTournament();

      if (result.success) {
        notify.success("Tournament ended", `"${title}" has ended.`);
        notifyMatchesFailure(matchesResult);
      } else {
        notify.error("End Tournament Failed", result.message);
      }
    },
  });
};

const handleStartQualifications = () => {
  const { title } = vm.tournament;

  confirm.require({
    message: `Are you sure you want to start Qualifications in "${title}"? Its qualification matches will be generated.`,
    header: "Start Qualifications",
    icon: "pi pi-exclamation-triangle",
    rejectProps: { label: "Cancel", severity: "secondary", outlined: true },
    acceptProps: { label: "Start Qualifications" },
    accept: async () => {
      const { result, refreshResult, matchesResult } = await vm.startQualifications();

      if (result.success) {
        notify.success("Qualifications started", `"${title}" is in Qualifications.`);
      } else {
        const problems = Object.values(result.errors ?? {}).flat();
        notify.error("Start Qualifications Failed", problems.length > 0 ? problems.join("\n") : result.error);
      }
      if (refreshResult && !refreshResult.success) {
        notify.error("Tournament Load Failed", refreshResult.message);
      }
      notifyMatchesFailure(matchesResult);
    },
  });
};

onMounted(async () => {
  const { result, matchesResult } = await vm.load();
  if (!result.success) {
    notify.error("Tournament Load Failed", result.message);
    return;
  }
  notifyMatchesFailure(matchesResult);
});
</script>

<template>
  <main class="container mx-auto px-4 py-8">
    <!-- Loading State -->
    <div v-if="vm.isLoadingTournament" class="text-center py-16">
      <div class="text-gray-500 dark:text-gray-400">
        <i class="pi pi-spin pi-spinner text-5xl mb-4 block"></i>
        <p class="text-xl">Loading tournament...</p>
      </div>
    </div>

    <!-- Error State -->
    <div v-else-if="vm.loadError" class="text-center py-16">
      <div class="text-gray-500 dark:text-gray-400">
        <i class="pi pi-exclamation-triangle text-5xl mb-4 block text-red-500"></i>
        <p class="text-xl mb-4">{{ vm.loadError }}</p>
      </div>
    </div>

    <!-- Tournament Content -->
    <div v-else-if="vm.tournament">
      <!-- Header -->
      <div class="mb-8">
        <div class="flex items-center gap-4 mb-2">
          <h1 class="text-3xl font-bold text-gray-900 dark:text-gray-100">
            {{ vm.tournament.title }}
          </h1>
          <Tag :value="vm.tournament.currentStage" :severity="stageSeverity" class="text-sm" />
          <Button
            v-if="vm.canManage"
            label="Start Qualifications"
            icon="pi pi-play"
            severity="success"
            :loading="vm.isStartingQualifications"
            @click="handleStartQualifications"
          />
          <!-- The spans show the tooltips, since a disabled button gets no mouse events -->
          <span
            v-if="vm.isCreator && vm.isInQualifications"
            v-tooltip.top="{ value: START_PLAYOFF_HINT, disabled: vm.canStartPlayoff }"
            class="inline-flex"
          >
            <Button
              label="Start Playoff"
              icon="pi pi-play"
              severity="success"
              :disabled="!vm.canStartPlayoff"
              :loading="vm.isStartingPlayoff"
              @click="handleStartPlayoff"
            />
          </span>
          <span
            v-if="vm.isCreator && !vm.isInPreparations"
            v-tooltip.top="{ value: endTournamentHint, disabled: vm.canEndTournament }"
            class="inline-flex"
          >
            <Button
              label="End Tournament"
              icon="pi pi-flag"
              severity="success"
              :disabled="!vm.canEndTournament"
              :loading="vm.isEndingTournament"
              @click="handleEndTournament"
            />
          </span>
        </div>
        <LinkifiedText
          v-if="vm.tournament.description"
          :text="vm.tournament.description"
          class="block text-gray-600 dark:text-gray-400 ml-14"
        />
      </div>

      <!-- Stage Tabs -->
      <Tabs v-model:value="vm.stageTab">
        <TabList>
          <Tab value="qualifications">Qualifications</Tab>
          <Tab value="playoff" :disabled="!vm.isPlayoffStarted">Playoff</Tab>
        </TabList>
        <TabPanels>
          <TabPanel value="qualifications">
            <!-- Preparations Stage Message -->
            <div v-if="vm.isInPreparations" class="text-center py-16">
              <div class="text-gray-500 dark:text-gray-400">
                <i class="pi pi-clock text-5xl mb-4 block"></i>
                <p class="text-xl mb-2">Tournament is in Preparations</p>
                <p class="text-sm">Matches will be generated when Qualifications start.</p>
              </div>
            </div>

            <div v-else-if="vm.isLoadingStageData" class="text-center py-12">
              <div class="text-gray-500 dark:text-gray-400">
                <i class="pi pi-spin pi-spinner text-4xl mb-4 block"></i>
                <p class="text-lg">Loading tournament data...</p>
              </div>
            </div>

            <div v-else>
              <!-- Standings -->
              <TournamentStandingsCard v-if="vm.participants.length > 0" :participants="vm.participants" />

              <!-- Qualification Matches Grid -->
              <div
                v-if="vm.qualificationMatches.length > 0"
                class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6"
              >
                <Card
                  v-for="match in vm.qualificationMatches"
                  :key="match.id"
                  class="w-full shadow-md hover:shadow-lg transition-shadow duration-200"
                >
                  <template #content>
                    <MatchSummary :match="match" :title="matchTitle(match)" :tournamentId="tournamentId" class="p-4" />
                  </template>
                </Card>
              </div>

              <div v-else class="text-center py-12">
                <div class="text-gray-500 dark:text-gray-400">
                  <i class="pi pi-inbox text-4xl mb-4 block"></i>
                  <p class="text-lg">No matches found</p>
                </div>
              </div>
            </div>
          </TabPanel>
          <TabPanel value="playoff">
            <div v-if="vm.isLoadingStageData" class="text-center py-12">
              <div class="text-gray-500 dark:text-gray-400">
                <i class="pi pi-spin pi-spinner text-4xl mb-4 block"></i>
                <p class="text-lg">Loading tournament data...</p>
              </div>
            </div>

            <!-- Bracket Charts -->
            <PlayoffBracketCharts
              v-else
              :tournamentId="tournamentId"
              :tournamentSize="vm.tournament.tournamentSize"
              :matches="vm.matches"
            />
          </TabPanel>
        </TabPanels>
      </Tabs>

      <!-- Management Tabs -->
      <Tabs :value="managementTab" class="mt-8" @update:value="handleTabChange">
        <TabList>
          <Tab value="participants">Participants</Tab>
          <Tab value="my-topics">My Topics</Tab>
          <Tab value="brought-topics">Brought Topics</Tab>
          <Tab value="settings">Settings</Tab>
        </TabList>
        <TabPanels>
          <TabPanel value="participants">
            <TournamentParticipantsPanel
              :tournament="vm.tournament"
              :read-only="vm.participantsReadOnly"
              :staff-only="vm.canManageStaffOnly"
            />
          </TabPanel>
          <TabPanel value="my-topics">
            <!-- Mounted only while open, so it reloads each time and shows a lock state changed since -->
            <TournamentTopicsPanel v-if="managementTab === 'my-topics'" :tournament="vm.tournament" />
          </TabPanel>
          <TabPanel value="brought-topics">
            <!-- Mounted only while open, so it reloads each time and shows topics played since -->
            <TournamentBroughtTopicsPanel v-if="managementTab === 'brought-topics'" :tournament="vm.tournament" />
          </TabPanel>
          <TabPanel value="settings">
            <TournamentStagePanel :tournament="vm.tournament" @rolled-back="handleRolledBack" />
            <TournamentSettingsPanel
              ref="settingsPanel"
              v-model:dirty="settingsDirty"
              :tournament="vm.tournament"
              :read-only="vm.settingsReadOnly"
              @updated="vm.applyTournament"
            />
          </TabPanel>
        </TabPanels>
      </Tabs>
    </div>
  </main>
</template>
