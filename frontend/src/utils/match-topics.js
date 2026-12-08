/**
 * The settings a round's topic picker starts with: sorted A–Z by priority, every filter box ticked, unavailable
 * topics hidden. An empty `hidden*` list means every box in that column is ticked. `hiddenPriorities` holds
 * priority indexes, 0-based like the API's `priorityIndex`.
 * @returns {{ sortKey: string, sortDirection: string, hiddenPriorities: Array<number>, hiddenOwners: Array<string>,
 *   showUnavailable: boolean }}
 */
export const defaultTopicPickerSettings = () => ({
  sortKey: "priority",
  sortDirection: "asc",
  hiddenPriorities: [],
  hiddenOwners: [],
  showUnavailable: false,
});

// Owners are ordered the same way when sorting topics and when listing them in the filter menu
const compareUsernames = (a, b) => a.localeCompare(b, undefined, { sensitivity: "base" });

/**
 * Whether a round's topic picker sorts as it starts: A–Z by priority.
 * @param {{ sortKey: string, sortDirection: string }} settings - The round's topic picker settings
 * @returns {boolean}
 */
export const isDefaultTopicSort = ({ sortKey, sortDirection }) => {
  const defaults = defaultTopicPickerSettings();
  return sortKey === defaults.sortKey && sortDirection === defaults.sortDirection;
};

/**
 * Whether a round's topic picker filters as it starts: every box ticked, unavailable topics hidden.
 * @param {{ hiddenPriorities: Array<number>, hiddenOwners: Array<string>, showUnavailable: boolean }} settings - The
 *   round's topic picker settings
 * @returns {boolean}
 */
export const isDefaultTopicFilter = ({ hiddenPriorities, hiddenOwners, showUnavailable }) =>
  hiddenPriorities.length === 0 && hiddenOwners.length === 0 && !showUnavailable;

/**
 * The boxes of a round's topic filter menu: every priority index, ascending, and every owner, A–Z ignoring case,
 * among all the given topics, so they don't change as topics become unavailable or are hidden.
 * @param {Array<Object>} topics - Every match topic from the API
 * @returns {{ priorityIndexes: Array<number>, owners: Array<string> }}
 */
export const topicFilterOptions = (topics) => ({
  priorityIndexes: [...new Set(topics.map((topic) => topic.priorityIndex))].sort((a, b) => a - b),
  owners: [...new Set(topics.map((topic) => topic.ownerUsername))].sort(compareUsernames),
});

/**
 * Whether a match topic passes a round's priority and owner filters: its priority and its owner are both ticked.
 * Co-authors don't count.
 * @param {Object} topic - A match topic from the API
 * @param {{ hiddenPriorities: Array<number>, hiddenOwners: Array<string> }} settings - The round's topic picker
 *   settings; `hiddenPriorities` holds priority indexes
 * @returns {boolean}
 */
export const matchesTopicFilters = (topic, { hiddenPriorities, hiddenOwners }) =>
  !hiddenPriorities.includes(topic.priorityIndex) && !hiddenOwners.includes(topic.ownerUsername);

/**
 * Sort match topics as a round's topic picker lists them. The direction orders owners' usernames, ignoring case;
 * priority always runs low to high. `priority` sorts by priority, then owner; `owner` by owner, then priority.
 * Owner and priority together identify one topic, so no further tie-break is needed.
 * @param {Array<Object>} topics - Match topics from the API
 * @param {{ sortKey: string, sortDirection: string }} settings - The round's topic picker settings
 * @returns {Array<Object>} A sorted copy
 */
export const sortTopics = (topics, { sortKey, sortDirection }) => {
  const direction = sortDirection === "desc" ? -1 : 1;
  const byOwner = (a, b) => direction * compareUsernames(a.ownerUsername, b.ownerUsername);
  const byPriority = (a, b) => a.priorityIndex - b.priorityIndex;
  const [first, second] = sortKey === "owner" ? [byOwner, byPriority] : [byPriority, byOwner];

  return [...topics].sort((a, b) => first(a, b) || second(a, b));
};

/**
 * Whether a match topic matches a search, ignoring case. Text matches anywhere in the title, the owner's or a
 * co-author's username. A whole number also matches that priority, and `#N` matches priority N only.
 * @param {Object} topic - A match topic from the API
 * @param {string} query - The search typed into the topic picker
 * @returns {boolean}
 */
export const matchesTopicSearch = (topic, query) => {
  const text = query.trim().toLowerCase();
  if (!text) return true;

  const priority = topic.priorityIndex + 1;
  const hashPriority = text.match(/^#(\d+)$/);
  if (hashPriority) return priority === Number(hashPriority[1]);
  if (/^\d+$/.test(text) && priority === Number(text)) return true;

  return [topic.topicTitle, topic.ownerUsername, ...topic.coAuthorUsernames].some((name) =>
    name.toLowerCase().includes(text),
  );
};
