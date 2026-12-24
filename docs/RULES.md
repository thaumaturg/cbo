# Rules and system flow

This guide is for anyone new to Competitive Bracket Organizer (CBO): players, tournament creators and topic authors. It explains how the game is played, how a tournament runs from start to finish, what you can and can't do at each point, and how the app enforces it.

Words in **bold** have an exact meaning in the app. [GLOSSARY.md](../GLOSSARY.md) defines them all.

## Contents

- [The game](#the-game)
- [People and roles](#people-and-roles)
- [Topics](#topics)
- [A tournament from start to finish](#a-tournament-from-start-to-finish)
  - [1. Preparations](#1-preparations)
  - [2. Qualifications](#2-qualifications)
  - [3. Playoff](#3-playoff)
  - [4. Ended](#4-ended)
  - [Rolling back and deleting](#rolling-back-and-deleting)
- [Recording a round](#recording-a-round)
- [Topic locks during a tournament](#topic-locks-during-a-tournament)
- [Quick reference: allowed and not allowed](#quick-reference-allowed-and-not-allowed)

## The game

CBO organizes tournaments of _Svoya Igra_ (Своя игра, "Own Game"), a quiz in the style of Jeopardy!. The game itself is played live, at a table. The app doesn't run it. It stores the questions, builds the matches, keeps the scores and runs the bracket, and it stops anything the rules don't allow.

What makes CBO tournaments special is that the participants bring the questions. Before the tournament, everyone writes **topics** and brings some of them. Those topics are then played in matches between the players.

### Topics and questions

A **topic** is a title plus 1 to 25 questions. Each question has a text, an answer, an optional comment for the host, and a **cost** between 1 and 150. A topic's costs can add up to at most 150. The classic topic is five questions costing 10, 20, 30, 40 and 50.

### A round at the table

A **round** plays exactly one topic:

1. The host (usually the tournament's Creator) announces the topic.
2. The host reads its questions one by one, from the cheapest to the most expensive.
3. After a question is read, players buzz in. The first to buzz answers.
4. A right answer wins the question's cost and closes the question.
5. A wrong answer loses the question's cost, and the other players may buzz in.
6. If nobody gets it right, the host reads the answer and moves on.

When the round is over, the Creator records it in the app: who answered which question, and whether they were right. See [Recording a round](#recording-a-round).

### Matches

A **match** is 2 to 4 players playing a fixed number of rounds, each with a different topic:

| Kind of match | Rounds | When                                                    |
| ------------- | ------ | ------------------------------------------------------- |
| Qualification | 4      | Qualifications stage                                    |
| Playoff match | 4      | Playoff stage                                           |
| **Final**     | 6      | The last match of the tournament                        |
| **Shootout**  | 1      | Only to break a **Tie** in a playoff match or the Final |

A match is _finished_ once all its rounds are recorded.

A player's **score** is what they won minus what they lost. Their **positive score** counts only what they won. Both are used to break ties.

## People and roles

### Accounts

Anyone can register. A username is 3 to 16 characters long and may only contain Latin letters, digits and underscores. An email is optional, and if you give one, no other account can use it. You sign in with your username or your email.

Capital letters don't matter in usernames: `andrejK` and `andrejk` are the same account, whether you're signing in or adding someone. The app always shows a username the way it was registered. Capital letters do matter in passwords.

Your **friend list** is a shortcut. It lets you pick people quickly when adding topic authors or tournament participants. It is one-sided: the person you add isn't asked or told. Anyone can still be added by their full username.

### Roles in a tournament

Whoever creates a tournament is its **Creator**, and they add everyone else with a role:

| Role          | Plays matches | Brings topics, up to  | Sees every topic before it's played | Runs the tournament |
| ------------- | ------------- | --------------------- | ----------------------------------- | ------------------- |
| **Creator**   | No            | 3 × the topic maximum | Yes                                 | Yes                 |
| **Organizer** | No            | 2 × the topic maximum | Yes                                 | No                  |
| **Player**    | Yes           | 1 × the topic maximum | No                                  | No                  |
| **Guest**     | No            | 1 × the topic maximum | No                                  | No                  |

"Runs the tournament" covers editing settings, managing participants, starting stages, recording rounds, confirming and reopening matches, unlocking topics, rolling back and deleting. Only the Creator can do these things.

Only participants can see a tournament. A tournament can have up to 5 participants per player of its size, so up to 60 for a 12-player tournament. A tournament has exactly one Creator, who can't be removed or given another role.

## Topics

### Writing topics

Everyone writes topics on the Topics page, one by one or by **importing** up to 50 at once from rows copied out of a spreadsheet. One account can own up to 1000 topics. The import preview highlights topics that don't have 5 questions with costs adding up to 150, but you can still import them.

- The **owner** manages the topic: edits it, deletes it, decides its authors, and is the only one who can bring it to a tournament.
- **Authors** are the people credited with writing the questions, up to 10. The owner is an author only if they list themselves.
- A **co-author** (an author who isn't the owner) sees the topic in their list and can read it, but can't change or delete it.

### Bringing topics to a tournament

Every participant can **bring** topics they own to a tournament. A topic can be brought to many tournaments, but only once to the same tournament.

Each topic you bring has a **priority**: #1, #2, and so on. You can leave an **empty slot** in the list. It still takes up a position.

The Creator sets a maximum number of topics per participant, 10 by default. Your role multiplies the maximum (see the table above). The maximum counts positions, empty slots included, and the app enforces it. There is no minimum ([why](adr/0007-topics-have-a-maximum-but-no-minimum.md)).

#### What priority is for

Priority is your suggestion of when your topic should be played. Lower numbers are usually played earlier. Light-hearted and experimental topics usually go first, because they are played in Qualifications, where nobody is knocked out. Serious topics go later, for the Playoff and the Final, where the stakes are high.

The app doesn't enforce priority. The Creator picks each round's topic from all the topics that can be played, and can sort and filter them by priority. If the Creator thinks a #1 topic is good enough for the Final, they can play it there.

### Who can see a topic

Topics stay secret until they are played, so players can't prepare for them. Before a topic is played in a tournament, only these people can see its title and questions:

- the tournament's Creator and Organizers
- the topic's owner and co-authors

Everyone else sees only that a participant brought a topic at a given priority. Once a round has played a topic, everyone in that tournament can open it. You can also open it in any other tournament you take part in, since you've already seen it played.

### When a topic can't be changed

A topic's title, description and questions can't change, and the topic can't be deleted, while either of these is true:

- It is **played**: a round in any tournament uses it.
- A **locked** participant brings it to a tournament in Qualifications or Playoff (see [Topic locks](#topic-locks-during-a-tournament)).

Its authors can always change.

A topic stops being played if every round that used it is deleted, for example by deleting the round, reopening a match or rolling a tournament back.

## A tournament from start to finish

A tournament passes through four **stages**. Only the Creator moves it from one to the next.

```mermaid
stateDiagram-v2
    direction LR
    Preparations --> Qualifications: Start Qualifications
    Qualifications --> Playoff: Start Playoff
    Playoff --> Ended: End Tournament
    Ended --> Playoff: Roll back
    Playoff --> Qualifications: Roll back
    Qualifications --> Preparations: Roll back
```

A Roll back can skip stages, for example from Ended straight to Preparations.

### 1. Preparations

Everything is still open to change:

- **Settings.** The Creator sets the title, the description, the topic maximum, the **tournament size** and the **qualification layout**. Today the only size is 12 players, the only one with a playoff bracket.
- **Participants.** The Creator adds, removes and changes the roles of participants.
- **Seeding.** Every player has a **seed**: 1, 2, 3 and so on. The Creator orders the players to set their seeds. A new player gets the next free seed, and removing a player closes the gap.
- **Topics.** Every participant brings, reorders and removes their topics freely, up to their maximum.

#### The qualification layout

The layout is the list of qualification matches, each naming the seeds that play in it. For example, `[1, 2, 3, 4]` is a match between seeds 1 to 4. The Creator can copy a **preset** and change it, or write their own:

- **Short**: 9 matches of 4 players. Every player plays 3 matches.
- **Long**: 12 matches of 4 players. Every player plays 4 matches.

Fairness is up to the Creator ([why](adr/0014-creators-define-the-qualification-layout.md)). The app doesn't check that everyone plays the same number of matches.

#### Starting the Qualifications

**Start Qualifications** checks everything at once and lists every problem it finds. It starts only when:

- the tournament has exactly as many Players as its size
- the layout has at least one match
- every match has 2 to 4 seeds, all between 1 and the size, with no seed twice in the same match
- no participant brings more topics than their role allows

A Player who brought few topics, or none, doesn't block the start.

When the Qualifications start, the app:

- creates one qualification match per layout match, with the players whose seeds it names
- **locks** every participant's topics (see [Topic locks](#topic-locks-during-a-tournament))
- fixes the Players: from now on, nobody can be added or removed as a Player, and nobody can become or stop being one
- freezes the settings and the seeding

### 2. Qualifications

The Creator plays the qualification matches in any order and records every round (see [Recording a round](#recording-a-round)).

#### Points

When a qualification match is finished, each player gets **points** for where they finished in it by score:

| Players in the match | 1st | 2nd | 3rd | 4th |
| -------------------- | --- | --- | --- | --- |
| 4                    | 3   | 2   | 1   | 0   |
| 3                    | 3   | 2   | 1   |     |
| 2                    | 4   | 2   |     |     |

Tied players share the points of the places they cover. For example, two players tied for 1st in a 4-player match get (3 + 2) / 2 = 2.5 each.

Points from different match sizes aren't really comparable, which is one reason fairness is left to the Creator.

#### Qualification places

The standings rank the players by their qualification matches only:

1. points
2. then total score
3. then total positive score
4. then seed, where seed 1 ranks highest

No two players can share a place. Until the Playoff starts, the standings keep changing with every round.

#### Starting the Playoff

**Start Playoff** works only once every qualification match is finished. It then:

- fixes each player's **qualification place**, which decides where they enter the bracket
- locks the qualification matches, so their rounds can no longer change
- creates the first playoff matches

### 3. Playoff

The Playoff is a double-elimination bracket. Players start in the **winners bracket**. Losing a match there **drops** you into the **losers bracket**. Losing a match in the losers bracket **eliminates** you.

Every playoff match has 4 players. The two with the highest scores **advance** and the other two lose.

#### The 12-player bracket

`Q5` means the player in 5th qualification place. Qualification places 1 to 4 skip the first matches and join in #3 and #4.

| Match     | Bracket | Players                                    | The 2 winners go to                | The 2 losers go to |
| --------- | ------- | ------------------------------------------ | ---------------------------------- | ------------------ |
| #1        | Winners | Q5, Q7, Q10, Q12                           | 1st winner to #3, 2nd winner to #4 | #5                 |
| #2        | Winners | Q6, Q8, Q9, Q11                            | 1st winner to #3, 2nd winner to #4 | #5                 |
| #3        | Winners | Q1, Q4, 1st winner of #1, 1st winner of #2 | #8                                 | #6                 |
| #4        | Winners | Q2, Q3, 2nd winner of #1, 2nd winner of #2 | #8                                 | #6                 |
| #5        | Losers  | losers of #1 and #2                        | #7                                 | eliminated         |
| #6        | Losers  | losers of #3 and #4                        | #7                                 | eliminated         |
| #7        | Losers  | winners of #5 and #6                       | #9                                 | eliminated         |
| #8        | Winners | winners of #3 and #4                       | Final                              | #9                 |
| #9        | Losers  | losers of #8, winners of #7                | Final                              | eliminated         |
| **Final** | —       | winners of #8 and #9                       | places 1 to 4                      | —                  |

```mermaid
flowchart LR
    P1["#1"] -- winners --> P3["#3"] & P4["#4"]
    P2["#2"] -- winners --> P3 & P4
    P1 & P2 -- losers --> P5["#5"]
    P3 & P4 -- winners --> P8["#8"]
    P3 & P4 -- losers --> P6["#6"]
    P5 & P6 -- winners --> P7["#7"]
    P8 -- losers --> P9["#9"]
    P7 -- winners --> P9
    P8 & P9 -- winners --> F["Final"]
```

The app creates a match as soon as all its players are known. Start Playoff creates #1 and #2. Once both are decided, the app creates #3, #4 and #5, and so on.

#### Ties and shootouts

A playoff match has a **tie** when the 2nd and 3rd best scores are equal, so the winners can't be told from the losers. Everyone with that score plays a **shootout**: a one-round match with a new topic. Players who score above the tie win and players who score below it lose. If the shootout ends tied too, those still tied play another one, until it's settled.

When the two winners have different scores, the higher score is the 1st winner. This matters in #1 and #2, where the 1st winner goes to #3 and the 2nd winner goes to #4. A winner settled earlier (in the match itself rather than a shootout) ranks above one settled later. Winners settled at the same time are ordered by score, then positive score, then qualification place. These orderings never call for a shootout. Only the line between winners and losers does.

#### The Final

The **Final** has 4 players and 6 rounds, and decides places 1 to 4. The player in 1st place is the **Champion**. Any equal scores in the Final are a tie: the tied players play shootouts for exactly the places they cover, lowest places first. Positive score and qualification place are never used to break a tie in the Final.

The app ranks only the top four. Everyone else is simply eliminated.

#### Confirming and reopening

Rounds are recorded one at a time, so a match's last round being saved doesn't send anyone on. Once a playoff match, shootout or Final is finished, the Creator **confirms** it ([why](adr/0012-playoff-results-are-confirmed-and-corrected-by-reopening.md)). Confirming:

- locks the match, so its rounds can't be added, changed or deleted
- settles its result: creates the next shootout if there's a tie, or gives every player their **outcome** (1st winner, 2nd winner or loser; or a place in the Final)
- creates every next match whose players are now all known

To fix a mistake in a confirmed match, the Creator **reopens** it. Reopening deletes every match created from its result and everything created after those, with all their rounds. Topics used in those rounds count as unplayed again. Before going ahead, the app lists every match it will delete and how many rounds each has. Confirming the match again rebuilds what comes next.

Qualification matches are never confirmed. They lock when the Playoff starts.

#### Ending the tournament

**End Tournament** works only once the Final is **decided**: it and any shootouts are confirmed and every place is settled.

### 4. Ended

Once a tournament has ended, nothing in it can change: no rounds, no participants, no settings and no topic lists. Topic locks no longer apply, so owners can edit their unplayed topics again. The only way to change an Ended tournament is to roll it back.

### Rolling back and deleting

The Creator can **roll back** a tournament to any earlier stage. It keeps that stage's results and wipes everything played after it:

| Roll back to   | What happens                                                                                                                                       |
| -------------- | -------------------------------------------------------------------------------------------------------------------------------------------------- |
| Playoff        | Only the stage changes. Every match and result stays, and the Playoff can go on.                                                                   |
| Qualifications | Deletes every playoff match, shootout and Final with their rounds. Qualification places are unfixed and qualification matches can be edited again. |
| Preparations   | Deletes every match and round. Clears all points and scores and every topic unlock. Settings, participants and seeding can be changed again.       |

Topics used in deleted rounds count as unplayed again.

The Creator can also **delete** a tournament at any stage. This deletes the tournament with all its matches and rounds. The topics themselves stay, since they belong to their owners.

## Recording a round

Only the Creator records rounds. For each round, they pick the round's topic and mark the answers.

### Picking the topic

The picker shows every topic brought to the tournament. A topic can be picked only if it is **available**:

- no other round in this tournament has played it
- neither its owner nor any of its authors plays in this match
- the participant who brought it is locked (their topics aren't unlocked for editing)

Since you can only bring topics you own, a player's own topics are never played in their own matches.

The filter menu shows how many topics each owner has left: topics no round of the tournament has played and no round of this match has picked yet, available or not. Sort by topics left to list the owners with the most left first, so rounds are spread across everyone's topics.

### Marking answers

A round is recorded in one of two modes.

**Standard mode**, for normal play. For each question, mark every player who answered as right or wrong. Players who didn't answer get no mark.

- A player can have at most one answer per question.
- At most one player can be right on a question.
- Right adds the question's cost. Wrong subtracts it.

**Override mode**, for experimental formats, special questions, disputes, corrections and anything else that doesn't fit. Instead of right or wrong, the Creator types each player's score for each question, from −9999 to 9999. Several players can score on the same question. A positive number counts towards the positive score, and a negative one doesn't.

### Order and corrections

- A match's rounds are played in order: round 2 can't be recorded before round 1.
- If a round is deleted, it has to be recorded again before any later round can be.
- Rounds can be changed or deleted until the match is locked: confirmed (playoff matches, shootouts and the Final), or the Playoff has started (qualification matches).
- Scores, points and standings update as soon as a round is saved.

## Topic locks during a tournament

Rounds read their topic live, so a topic must not change while it might be read out ([why](adr/0017-tournament-topics-lock-at-start-and-unlock-per-participant.md)). From Start Qualifications until the tournament ends, every participant is **locked**. While you are locked:

- You can still bring more topics, but only at the end of your list, with no empty slots, and within your maximum.
- You can't reorder or remove the topics you already brought.
- You can't edit the content of any topic you brought, in any tournament.

If you need to change something, ask the Creator outside the app to **unlock** your topics. While you are unlocked:

- You can reorder your topics, including played ones, and remove and edit the ones that haven't been played.
- None of your topics can be picked for a round.

When you are done, you or the Creator **locks** your topics again, and they can be played.

Played topics are an exception. Once a round has played your topic, you can't remove it from the tournament and its content can't change, even while you are unlocked. While unlocked, you can still move it to another priority. Its authors can still change.

If you are unlocked in one tournament but locked in another that has the same topic, its content stays locked.

## Quick reference: allowed and not allowed

| Action                                                    | Who                               | When                                                                              |
| --------------------------------------------------------- | --------------------------------- | --------------------------------------------------------------------------------- |
| Create a tournament                                       | Anyone                            | Any time                                                                          |
| See a tournament                                          | Its participants                  | Any stage                                                                         |
| Edit settings, layout, title or description               | Creator                           | Preparations only                                                                 |
| Change the seeding                                        | Creator                           | Preparations only                                                                 |
| Add, remove or change Players                             | Creator                           | Preparations only                                                                 |
| Add or remove Organizers and Guests, or swap between them | Creator                           | Until Ended. Not someone whose topic has been played                              |
| Remove the Creator or change their role                   | Nobody                            | Never                                                                             |
| Bring, reorder or remove topics                           | Each participant, own topics only | Freely in Preparations. While locked, only add at the end. Never once Ended       |
| Unlock a participant's topics                             | Creator                           | Qualifications and Playoff                                                        |
| Lock a participant's topics again                         | Creator or that participant       | Qualifications and Playoff                                                        |
| Record, change or delete rounds                           | Creator                           | Until the match is locked                                                         |
| Start Qualifications                                      | Creator                           | Preparations, once every check passes                                             |
| Start Playoff                                             | Creator                           | Qualifications, once every qualification match is finished                        |
| Confirm a playoff match, shootout or Final                | Creator                           | Playoff, once it is finished                                                      |
| Reopen a confirmed match                                  | Creator                           | Playoff                                                                           |
| End Tournament                                            | Creator                           | Playoff, once the Final is decided                                                |
| Roll back                                                 | Creator                           | To any earlier stage                                                              |
| Delete a tournament                                       | Creator                           | Any stage                                                                         |
| Edit or delete a topic                                    | Its owner                         | Not while played, or while a locked participant brings it to a running tournament |
| Change a topic's authors                                  | Its owner                         | Any time                                                                          |
| Read a topic                                              | Its owner and co-authors          | Any time. Others only as described in [Who can see a topic](#who-can-see-a-topic) |
