# Home stats read list totals until a stats endpoint

The home screen shows a logged-in account two numbers: the topics they wrote and the tournaments they took part in. For now it gets them from the existing list endpoints without any backend change: it asks `GET /Topics?isAuthor=true` and `GET /Tournaments?role=Player` for a page of one item and shows each page's `totalCount`. So "written" means the account is an **Author** of the topic (co-authors count, an owner who isn't an author doesn't), and "taken part in" means the account is a Player in the tournament, in any **Stage**. We plan a bigger stats feature, and when it comes this shortcut should be replaced by a dedicated endpoint, such as `GET /Stats/Me`, that returns every stat in one response.

## Considered options

- **A dedicated stats endpoint now**: one request, and a place for later stats and for filters the lists don't have, such as counting only Started or Ended tournaments. It needs a query, an endpoint, a frontend service and tests for two numbers, so we postponed it until the stats feature.

## Consequences

- The home screen makes two requests and each one fetches an item it doesn't show.
- The stats can only be counted the way the list filters allow. `GET /Tournaments` filters by one stage at a time, so "only tournaments that have Started" can't be counted with one request.
- Changing what the topics or tournaments lists filter on also changes the home stats.
- When the stats endpoint comes, `HomeView.vue` should call it instead of the list endpoints, and this ADR should be superseded.
