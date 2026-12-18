# C# style

The C# style for the backend. It starts from the [dotnet/runtime coding style](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md) and takes rules from [Frederik Höft's guide](https://github.com/frederik-hoeft/csharp-style-guide) and [NI's guide](https://github.com/ni/csharp-styleguide). Where they disagree, the table in [Where the sources disagree](#where-the-sources-disagree) says which one wins.

Code is read more often than it is written, and often in a diff with no IDE to show types. The rules make the type of a variable and the kind of a name (constant, field, static, local) visible at a glance.

## How the rules are enforced

[`backend/.editorconfig`](../backend/.editorconfig) holds every rule a tool can check, and [`backend/Directory.Build.props`](../backend/Directory.Build.props) turns on `EnforceCodeStyleInBuild`, so `dotnet build` reports violations as warnings, not only the editor. Rules marked 💻 below are checked on build. The others are checked in review.

Most violations fix themselves: run `dotnet format backend/backend.slnx` from the repo root, or apply the editor's quick fix. Renames to match the naming rules are by hand.

## Formatting

- 💻 Allman braces: every brace on its own line. Auto-properties, short initializers and empty blocks may stay on one line.
- 💻 Four spaces, no tabs. The rest of the whitespace rules are in `.editorconfig`.
- 💻 A control flow body that spans more than one line has braces. A single-line body may leave them off:

  ```csharp
  if (result.IsFailure)
      return result.Failure.ToProblem();
  ```

- 💻 File-scoped namespaces. `using` directives at the top of the file, outside the namespace, `System` first.
- 💻 No unused `using` directives.
- No `#region`. If a file needs regions to be readable, split it.

## Naming

| Kind                                                    | Style            | Example                          |
| ------------------------------------------------------- | ---------------- | -------------------------------- |
| Types, namespaces, methods, local functions, properties | PascalCase       | `PlayoffBracket`, `CreateToken`  |
| Interfaces                                              | `I` + PascalCase | `ICurrentUserService`            |
| Type parameters                                         | `T` + PascalCase | `TRequest`                       |
| Parameters and locals                                   | camelCase        | `tournamentId`                   |
| Constants, both fields and locals                       | PascalCase       | `TitleLengthMax`                 |
| Non-public static fields, `static readonly` included    | `s_camelCase`    | `s_passwordValidationErrorCodes` |
| Non-public instance fields                              | `_camelCase`     | `_tournamentAccessService`       |
| Public fields (structs only, when a property won't do)  | PascalCase       | `Score`                          |

All of the table is 💻. In addition:

- 💻 A method that returns `Task` or `ValueTask` ends in `Async`, and a method that doesn't, doesn't. Test projects are exempt: test methods are named as sentences (`Reopening_a_match_deletes_its_shootouts`), and assertion helpers like `await TestTournament.Succeeded(response)` read better without the suffix.
- Names are spelled out. Common abbreviations like `Id` are fine, and short-lived locals like loop counters may be one letter.
- Two-letter acronyms keep both capitals (`IO`), longer ones are words (`Http`, `Jwt`).

## Types and members

- 💻 Explicit types, never `var`. The type should be visible without an IDE, and an un-awaited `Task` can't pass for its result. The only exception is an anonymous type, where `var` is the only option.
- 💻 Target-typed `new` when the type is already on the left: `List<Match> matches = new();`. Collection expressions are fine too: `List<Match> matches = [];`.
- 💻 Keywords instead of BCL type names: `int` and `string.Empty`, not `Int32` and `String.Empty`.
- 💻 No `this.`.
- 💻 Accessibility is always written, first among the modifiers: `private static`, not `static`. Modifiers follow the order in `.editorconfig`.
- 💻 A field that is never reassigned is `readonly`.
- 💻 No public nested types: group types with namespaces instead. Private nested types are fine, and test classes may nest the types they test with. `Limits` is the one exception, since the frontend export reads its nested-class shape ([ADR 0010](adr/0010-domain-limits-live-in-code-and-ship-to-the-frontend-at-build-time.md)).
- One top-level type per file, named after it. Tightly coupled types, like a request and the records it is built from, may share a file.
- Primary constructors are for dependency injection. Each parameter is either passed to the base constructor or copied into a `private readonly` field, and members use the field:

  ```csharp
  public sealed class EndTournamentCommandHandler(
      CboDbContext dbContext,
      ITournamentAccessService tournamentAccessService) : CommandHandler<EndTournamentCommand>(dbContext)
  {
      private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
  ```

  A bare parameter reads like a local and can be reassigned, so the `_` prefix is what marks it as state.

## Comments

Comments are optional. Write one when the code can't say it all: a rule, an edge case, a race, why a value can be null. Skip comments that only restate the code, like "The match's id.", "// Navigation properties" or "// One-to-many: Topic -> Questions".

- A comment about a declaration is an XML doc comment: on a type, member, field, constant or test method. `//` comments go inside bodies, and explain why the lines after them do what they do.
- Name code with `<see cref="..."/>` rather than in plain text, so the compiler checks the name. Use `<c>` for anything a cref can't point to, like a test in another project.
- Document only the parameters that need it.
- 💻 Doc comments must be valid: well-formed XML, `<param>` names that match the parameters and `cref`s that point to real symbols. A rename that breaks a comment shows up as a build warning.
- Comments on request and response types, and on their properties, also become descriptions in `openapi/v1.json` and in Scalar. Write them for someone calling the API. Leave out ADR numbers, frontend dialogs and validator internals.

## Where the sources disagree

| Topic                            | Rule here                              | From                   |
| -------------------------------- | -------------------------------------- | ---------------------- |
| `var`                            | Never, even when the type is obvious   | Frederik               |
| Public nested types              | Not allowed                            | NI                     |
| `this.`                          | Never                                  | NI                     |
| `#region`                        | Not used                               | NI                     |
| Constants                        | PascalCase, not `SCREAMING_SNAKE_CASE` | NI                     |
| Static fields                    | `s_camelCase`                          | Frederik               |
| `Async` suffix                   | Required, except for test methods      | Frederik               |
| Several top-level types per file | Allowed for tightly coupled types      | Frederik               |
| Braces                           | Optional around a single-line body     | dotnet/runtime, not NI |
