const INT32_MIN = -(2 ** 31);
const INT32_MAX = 2 ** 31 - 1;

/**
 * Write a qualification layout as JSON with one match per line, the way the layout editor shows it.
 * @param {number[][]} layout - Matches in match order, each listing seeds in seat order
 * @returns {string}
 */
export const stringifyQualificationLayout = (layout) => {
  if (layout.length === 0) return "[]";
  const matches = layout.map((seeds) => `  [${seeds.join(", ")}]`);
  return `[\n${matches.join(",\n")}\n]`;
};

/**
 * Read the layout editor's text. Only checks that it is a list of lists of whole numbers; whether the layout fits the
 * tournament is the server's call.
 * @param {string} text - The editor's JSON
 * @returns {{ layout: number[][], error: null } | { layout: null, error: string }}
 */
export const parseQualificationLayout = (text) => {
  const invalid = (error) => ({ layout: null, error });

  if (!text?.trim()) return invalid("The qualification layout is required. Write [] for no matches.");

  let layout;
  try {
    layout = JSON.parse(text);
  } catch (error) {
    return invalid(`The qualification layout isn't valid JSON: ${error.message}`);
  }

  if (!Array.isArray(layout)) {
    return invalid("The qualification layout must be a list of matches, for example [[1, 2, 3, 4], [5, 6, 7, 8]].");
  }

  for (const [index, seeds] of layout.entries()) {
    const matchNumber = index + 1;
    if (!Array.isArray(seeds)) {
      return invalid(`Match ${matchNumber} must be a list of seeds, for example [1, 2, 3, 4].`);
    }

    for (const seed of seeds) {
      if (!Number.isInteger(seed)) {
        return invalid(`Match ${matchNumber}: ${JSON.stringify(seed)} isn't a whole number.`);
      }
      if (seed < INT32_MIN || seed > INT32_MAX) {
        return invalid(`Match ${matchNumber}: seed ${seed} is out of range.`);
      }
    }
  }

  return { layout, error: null };
};
