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
 * Whether a round's topic picker sorts as it starts: by priority, owners A–Z. Sorting by owner or by topics left, or
 * Z–A, isn't.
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
 * Each owner's topics left: how many of the tournament topics they bring no saved round of the tournament uses, in
 * any match, and no round of this match has chosen in the form. Topics count whether or not they are available to
 * this match.
 * @param {Array<Object>} topics - Every match topic from the API
 * @param {Array<string>} chosenTopicIds - The topics chosen by every round of this match in the form, saved or not,
 *   the asking round's own choice included
 * @returns {Map<string, number>} Topics left by owner's username, with every owner among the topics, even at 0
 */
export const topicsLeftByOwner = (topics, chosenTopicIds) => {
  const topicsLeft = new Map();
  for (const topic of topics) {
    const isLeft = !topic.isPlayedInTournament && !chosenTopicIds.includes(topic.topicId);
    topicsLeft.set(topic.ownerUsername, (topicsLeft.get(topic.ownerUsername) ?? 0) + (isLeft ? 1 : 0));
  }
  return topicsLeft;
};

/**
 * Sort match topics as a round's topic picker lists them. The direction orders owners' usernames, ignoring case;
 * priority always runs low to high. `priority` sorts by priority, then owner; `owner` by owner, then priority;
 * `topicsLeft` by the owner's topics left, most first, then owner, then priority. Owner and priority together identify
 * one topic, so no further tie-break is needed.
 * @param {Array<Object>} topics - Match topics from the API
 * @param {{ sortKey: string, sortDirection: string }} settings - The round's topic picker settings
 * @param {Map<string, number>} [topicsLeft] - Each owner's topics left (see `topicsLeftByOwner`); needed only to
 *   sort by `topicsLeft`
 * @returns {Array<Object>} A sorted copy
 */
export const sortTopics = (topics, { sortKey, sortDirection }, topicsLeft = new Map()) => {
  const direction = sortDirection === "desc" ? -1 : 1;
  const byOwner = (a, b) => direction * compareUsernames(a.ownerUsername, b.ownerUsername);
  const byPriority = (a, b) => a.priorityIndex - b.priorityIndex;
  const byTopicsLeft = (a, b) => (topicsLeft.get(b.ownerUsername) ?? 0) - (topicsLeft.get(a.ownerUsername) ?? 0);
  const comparers = {
    priority: [byPriority, byOwner],
    owner: [byOwner, byPriority],
    topicsLeft: [byTopicsLeft, byOwner, byPriority],
  }[sortKey] ?? [byPriority, byOwner];

  return [...topics].sort((a, b) => comparers.reduce((order, compare) => order || compare(a, b), 0));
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
