# Screen logic lives in composable view models

A screen's state, derived state, rules and actions live in one composable, its view model, under `src/view-models/<screen>/`. The `.vue` file keeps the template and the wiring to component-only APIs: the router, dialogs, toasts, template refs and emits. View models use only Vue's reactivity API and get their inputs as getters, so they can be tested later without a host component.

Views of 500 to 1000 lines mixed state, rules and template, and their rules couldn't be tested, because they only ran inside a mounted component. The `TopicView` pilot cut its script from about 550 lines to about 150, with no change in behaviour. The rules every view model follows, and which screens get one, are in the [frontend view models spec](../specs/frontend-view-models.md).

## Considered Options

- **Keep everything in `<script setup>`, extracting only reusable composables** (the status quo): rejected because it leaves both problems above.
- **View models as classes wrapped in `reactive()`,** ported from a Blazor/C# project: rejected. Their only advantage was porting an inheritance chain CBO doesn't have, and they bring proxy pitfalls: arrow-function methods, `#private` fields, loading in constructors.
- **A Pinia store per screen**: rejected because stores are app-wide singletons, while screen state belongs to one mounted screen.
- **The full blueprint** (metadata-driven inputs, OpenAPI → zod validation, a wrapper component kit): rejected. CBO's rules are in FluentValidation (ADR-0011), limits already ship through `domain-limits.json` (ADR-0010), and vee-validate (ADR-0005) covers forms.

## Consequences

- Screens with rules or derived state get a view model. Thin screens and `TournamentForm` don't; the spec says why.
- `use-list-query.js` is the one composable bound to the router on purpose.
- Toasts that follow a reload now appear after the reload.
- TypeScript, tests and splitting templates remain open decisions.
