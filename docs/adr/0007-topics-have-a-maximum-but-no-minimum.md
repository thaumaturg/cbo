# Topics have a maximum but no minimum

A tournament limits how many topics a participant may bring, but doesn't ask for a minimum. It used to have both. We first stopped enforcing the minimum, because tournament topics save after every edit (add, remove, reorder), and a Player who is building their list would otherwise be blocked until they reached the minimum in one go. Having Start enforce a number that saving ignores would just move the surprise to the Creator. For a while the minimum stayed in the settings as guidance for participants. A setting that affects nothing isn't worth filling in or explaining, so we removed it. The maximum is enforced. It counts priority positions, so tournament topics and the empty slots between them both count (`priorityIndex < max`).

## Consequences

- A tournament can start with Players who brought only a few topics, or none at all.
- The minimums saved with existing tournaments were dropped with the column and can't be recovered.
