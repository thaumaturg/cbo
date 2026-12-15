const PLAYED_REASON = "Played in this tournament, so it can't be removed";

/**
 * The row model of `useTournamentTopicsViewModel`: the tournament topics in priority order as table rows, with empty
 * slots taking positions between them, and the request payload they save as. Played rows carry `unremovableReason`,
 * which `TopicsTable` shows on their lock icon.
 */
export function useTournamentTopicRows() {
  let emptySlotCounter = 0;
  const createEmptySlot = () => ({ key: `empty-slot-${emptySlotCounter++}`, isEmptySlot: true });

  const toTopicRow = (topic, isPlayedInTournament = false) => ({
    ...topic,
    key: topic.id,
    topicId: topic.id,
    unremovableReason: isPlayedInTournament ? PLAYED_REASON : null,
  });

  const buildList = (dtos, ownedTopics) => {
    const ownedById = new Map(ownedTopics.map((topic) => [topic.id, topic]));
    const sorted = [...dtos].sort((a, b) => a.priorityIndex - b.priorityIndex);
    const rows = [];
    for (const dto of sorted) {
      while (rows.length < dto.priorityIndex) {
        rows.push(createEmptySlot());
      }
      rows.push(
        toTopicRow(ownedById.get(dto.topicId) ?? { id: dto.topicId, title: dto.topicTitle }, dto.isPlayedInTournament),
      );
    }
    return rows;
  };

  const toPayload = (rows) =>
    rows
      .map((row, index) => ({ row, index }))
      .filter(({ row }) => !row.isEmptySlot)
      .map(({ row, index }) => ({ topicId: row.topicId, priorityIndex: index }));

  return {
    createEmptySlot,
    toTopicRow,
    buildList,
    toPayload,
  };
}
