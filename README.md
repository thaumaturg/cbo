# Competitive Bracket Organizer

**Live at [brackets.icu](https://brackets.icu)**

Competitive Bracket Organizer (CBO) runs tournaments of _Svoya Igra_ (Своя игра), a quiz in the style of Jeopardy!. Participants write topics of questions and bring them to a tournament. Players then compete in qualification matches, followed by a double-elimination playoff and a Final. The game is played live at the table. CBO stores the topics, builds the matches, keeps the scores, runs the bracket and enforces the rules.

It is a .NET 10 API with a Vue single-page app and a PostgreSQL database, shipped as one Docker image behind a Caddy reverse proxy.

## Documentation

| Document                               | What it covers                                                                      |
| -------------------------------------- | ----------------------------------------------------------------------------------- |
| [Rules and system flow](docs/RULES.md) | How the game is played, how a tournament runs, and what the app allows and prevents |
| [Glossary](GLOSSARY.md)                | The exact meaning of every domain term                                              |
| [Development](docs/DEVELOPMENT.md)     | Setting up a local environment, then building and running the app                   |
| [Deployment](docs/DEPLOYMENT.md)       | Taking an empty Ubuntu server to a running HTTPS deployment, and day-2 operations   |
| [Architecture decisions](docs/adr/)    | Why the app is built the way it is                                                  |
