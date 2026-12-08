using Cbo.Core.Cqrs;

namespace Cbo.Core.Participants;

/// <summary>Unlock topics, see the glossary: lets one participant change their tournament topics.</summary>
public sealed record UnlockTopicsCommand(Guid TournamentId, Guid ParticipantId) : ICommand;
