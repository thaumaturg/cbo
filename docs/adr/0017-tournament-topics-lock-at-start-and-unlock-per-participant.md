# Tournament topics lock at start and unlock per participant

Rounds read their topic live: a round points at the topic, its answers point at the topic's questions, and costs are read from those questions. An owner who edited or deleted an unplayed topic during a tournament could therefore change it while the Creator was reading it out. Participants also couldn't bring more topics once the tournament started, and Shootouts can use up the pool. We decided that Start Qualifications locks every participant's tournament topics. A locked participant can still bring topics, but only at the end of their list. The content of anything a locked participant brings can't change in any tournament, because a topic is shared between tournaments. To make other changes, the Creator unlocks one participant. That participant can then reorder all their topics, and remove and edit the ones that haven't been played. None of their topics is Available until they or the Creator lock them again. A Played topic can't be removed and its content stays locked even when its participant is unlocked, but it can be moved to another priority, and its authors can change.

## Considered Options

- **The Creator confirms tournament topics during Preparations**: rejected, because nothing needs protecting before rounds can be played. It would also add a step and a new question: what happens when Start Qualifications is pressed while some topics aren't confirmed? Start Qualifications already is the Creator accepting things as they stand.
- **Unlock one tournament topic at a time**: rejected, because reordering touches many topics anyway, and a participant's list is saved as a whole.
- **Keep unlocked topics Available**: rejected, because the Creator could pick a topic for a round while its owner is still editing it.
- **Lock only played topics, leaving the rest editable**: this is what we did before. It leaves the window between picking a topic and saving its round.
- **Stop treating a topic as played once its rounds are deleted**: kept as it is. Played is still worked out from rounds, so after a Roll back or a Reopen deletes them, the topic is editable again. No recorded score depends on it then.

## Consequences

- The lock is a state of the participant, not of each tournament topic. A tournament topic's priority is fixed while its participant is locked. Priority is only a suggestion to the Creator, so it can change while unlocked even once the topic is played; a played topic just can't be removed. The old `TournamentTopic.IsApproved` column, which was never used, is dropped.
- Locks apply in Qualifications and Playoff only. Once a tournament has Ended, its unplayed topics can be edited again. Start Qualifications starts everyone locked, and rolling back to Preparations clears every unlock.
- A topic's content can change only when it isn't Played and no locked participant brings it to a tournament in Qualifications or Playoff. If an owner is unlocked in one tournament but locked in another that has the same topic, they still can't edit its content.
- Authors can always change, played or locked, through the same update request as before (ADR-0006). The server accepts the request only if the content is unchanged. A new author who already played the topic in a match is accepted: Availability is checked only when a round picks its topic.
- The topic limits stay fixed once the tournament starts. A participant at their maximum can't bring more.
- Asking for an unlock happens outside the app.
