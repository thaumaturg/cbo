# Topic authors are saved with the topic

A topic's co-authors used to have their own endpoints (`Topics/{topicId}/authors`), which saved each add or remove at once, while the topic's details and questions waited for Save. On the topic page the two sat side by side, so one Save button covered only part of what the user had edited. We dropped the author endpoints. The create-topic and update-topic requests now carry the full list of author usernames, and the command handler syncs it in the same transaction as the details and questions (see ADR-0003): the whole topic is saved, or none of it. Every author problem comes back as a field error on its row (`authors[i].username`), the same way question problems do.

## Considered options

- **Keep the author endpoints and have the frontend call them after the topic save**: needs no backend change, but it isn't atomic. The topic can save while an author add fails, and the user is left with a half-saved topic and a confusing error.
- **Keep the author endpoints alongside the batched save**: leaves two ways to change authors, with two sets of rules to keep consistent.

## Consequences

- `TopicResponse.Authors` is the only way to read authors; there is no author resource anymore.
- The request's author list is everyone who wrote the topic, the owner included when they wrote it too. There is no separate `isAuthor` flag: the owner is credited as an author exactly when listed, so the topic page has a single list, which starts with the owner on a new topic. At most `Limits.Topics.AuthorsMax` people can be listed, the owner counting like anyone else. The response still lists the owner's row, with `isAuthor` false when the owner isn't an author. Import Topics has no list, so it keeps an "I'm an author" flag for the topics it creates.
- A played or locked topic's authors can still change through the same request, as long as the rest of the topic is unchanged (see ADR-0017).
