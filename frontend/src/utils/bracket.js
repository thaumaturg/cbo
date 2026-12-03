import { PLAYOFF_BRACKETS } from "@/domain/limits.js";
import { bracketPositionTitle, matchTitle } from "@/utils/match.js";

// How the 12-player bracket is drawn: the Final on top, the winners bracket (#8) and losers bracket (#9) feeding it
// below. This is a drawing choice, not the template's connections: #1 and #2 both feed #3 and #4, losers drop from the
// winners bracket into the losers bracket, and #8 feeds #9, so a tree can't be derived from the template's sources.
const LAYOUT = {
  position: "Final",
  feeders: [
    {
      position: "Playoff8",
      feeders: [
        { position: "Playoff3", feeders: [{ position: "Playoff1" }] },
        { position: "Playoff4", feeders: [{ position: "Playoff2" }] },
      ],
    },
    {
      position: "Playoff9",
      feeders: [{ position: "Playoff7", feeders: [{ position: "Playoff5" }, { position: "Playoff6" }] }],
    },
  ],
};

/**
 * The Playoff's bracket as a single OrganizationChart tree, the Final at its root.
 *
 * A match that exists is a node with `data.match`; one that doesn't exist yet is a placeholder with `data.slotLabels`, the
 * template's labels for its players. A match's shootouts sit above it in play order, the last one linking to the
 * match it feeds.
 * @param {number} tournamentSize - The tournament's size
 * @param {Array<Object>} matches - The tournament's matches from the API
 * @returns {Object|null} The tree's root, or null when the size has no bracket
 */
export const playoffBracketChart = (tournamentSize, matches) => {
  const bracket = PLAYOFF_BRACKETS[tournamentSize];
  if (!bracket) return null;

  const matchesByPosition = new Map();
  const shootoutsBySettledMatchId = new Map();
  for (const match of matches) {
    if (match.type === "Shootout") {
      if (!shootoutsBySettledMatchId.has(match.settledMatchId)) shootoutsBySettledMatchId.set(match.settledMatchId, []);
      shootoutsBySettledMatchId.get(match.settledMatchId).push(match);
    } else if (match.bracketPosition) {
      matchesByPosition.set(match.bracketPosition, match);
    }
  }

  const buildNode = ({ position, feeders = [] }) => {
    const children = feeders.map(buildNode);
    const match = matchesByPosition.get(position);

    if (!match) {
      const slotLabels = bracket[position].slots.map((slot) => slot.label);
      return { key: position, data: { title: bracketPositionTitle(position), slotLabels }, children };
    }

    const shootouts = (shootoutsBySettledMatchId.get(match.id) ?? []).sort(
      (a, b) => a.shootoutNumber - b.shootoutNumber,
    );
    return shootouts.reduce(
      (node, shootout) => ({
        key: shootout.id,
        data: { title: matchTitle(shootout, match), match: shootout },
        children: [node],
      }),
      { key: match.id, data: { title: matchTitle(match), match }, children },
    );
  };

  return buildNode(LAYOUT);
};
