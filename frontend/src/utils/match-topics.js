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
