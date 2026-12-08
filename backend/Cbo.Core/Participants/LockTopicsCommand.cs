using Cbo.Core.Cqrs;

namespace Cbo.Core.Participants;

/// <summary>Lock topics, see the glossary: makes one unlocked participant Locked again.</summary>
public sealed record LockTopicsCommand(Guid TournamentId, Guid ParticipantId) : ICommand;
