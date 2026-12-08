/**
 * The settings a round's topic picker starts with: sorted A–Z by priority, every filter box ticked, unavailable
 * topics hidden. An empty `hidden*` list means every box in that column is ticked.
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
 * Sort match topics as a round's topic picker lists them. The direction orders owners' usernames, ignoring case;
 * priority always runs low to high. `priority` sorts by priority, then owner; `owner` by owner, then priority.
 * Owner and priority together identify one topic, so no further tie-break is needed.
 * @param {Array<Object>} topics - Match topics from the API
 * @param {{ sortKey: string, sortDirection: string }} settings - The round's topic picker settings
 * @returns {Array<Object>} A sorted copy
 */
export const sortTopics = (topics, { sortKey, sortDirection }) => {
  const direction = sortDirection === "desc" ? -1 : 1;
  const byOwner = (a, b) =>
    direction * a.ownerUsername.localeCompare(b.ownerUsername, undefined, { sensitivity: "base" });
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
