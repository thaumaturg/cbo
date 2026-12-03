# Creators define the qualification layout

The Creator picks a **Tournament size** and gives the tournament its own **Qualification layout**: a list of matches, each listing the seeds that play in it, written as JSON or copied from a **Preset layout**. Each tournament stores its whole layout. We replaced fixed Formats because every new layout needed a code change, and Creators want to try layouts of their own. Fairness, such as every player playing the same number of matches or the same mix of match sizes, is deliberately left to the Creator. Points aren't comparable across match sizes, so an unfair layout is possible, and that is the Creator's choice. During Preparations, size, players and layout may disagree with each other. They are only checked against each other at Start Qualifications.

## Considered Options

- **Format, one select of fixed shapes (the old ADR 0013)**: we did this and dropped it. Each layout was an enum value plus a hardcoded table, so trying a new layout meant a release.
- **Enforce fair layouts**: rejected so Creators can experiment.
- **Check the full layout on save**: rejected so the Creator can change size, players and layout in any order during Preparations. Saving only checks what blocks abuse: the layout is a list of lists of whole numbers, has at most `size × 2` matches, and has at most 4 seeds per match.
- **Remember which preset a layout came from**: rejected, because a layout is a layout wherever it came from, and a stored preset name could drift from the matches.

## Consequences

- A size can be chosen only if a playoff bracket exists for it. Brackets are keyed by size, so today 12 is the only size.
- Presets are code, use 1-based seeds, and ship to the frontend with the limits (ADR 0010). Changing a preset never touches existing tournaments.
- Start Qualifications reports every problem with the size, players and layout at once.
