using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Results;
using Microsoft.AspNetCore.Identity;

namespace Cbo.Core.Topics;

/// <summary>
/// Creates the topic with its questions, the current user as its owner, and its authors, unless the account already
/// owns as many topics as allowed. The owner is credited as an author when listed among them.
/// <see cref="CreateTopicRequestValidator"/> has already checked the request; this handler checks the authors'
/// accounts.
/// </summary>
public sealed class CreateTopicCommandHandler(
    CboDbContext dbContext,
    ICurrentUserService currentUserService,
    ILookupNormalizer lookupNormalizer) : CommandHandler<CreateTopicCommand, Guid>(dbContext)
{
    private readonly ICurrentUserService _currentUserService = currentUserService;
    private readonly ILookupNormalizer _lookupNormalizer = lookupNormalizer;

    protected override async Task<Result<Guid>> ExecuteAsync(CreateTopicCommand command, CancellationToken cancellationToken)
    {
        Guid currentUserId = _currentUserService.GetRequiredCurrentUserId();

        List<AuthorAccount> authors = await AuthorLookup.LookUpAsync(
            DbContext, _lookupNormalizer, command.AuthorUsernames, cancellationToken);

        IReadOnlyList<FieldError> fieldErrors = AuthorRules.CheckAccounts(authors);
        if (fieldErrors.Count > 0)
            return TopicFailures.Invalid(fieldErrors);

        int ownedCount = await TopicRules.CountOwnedAsync(DbContext, currentUserId, cancellationToken);
        Failure? capFailure = TopicCountRules.CheckOwnedTopicsCap(ownedCount, addedCount: 1);
        if (capFailure is not null)
            return capFailure;

        CreditedAuthors credited = CreditedAuthors.Split(authors, currentUserId);

        // The id is set here rather than by the database default, so it is known before the save
        Topic topic = TopicFactory.Create(
            Guid.CreateVersion7(), command.Title, command.Description, command.Questions, currentUserId, credited.OwnerIsAuthor);

        foreach (Guid coAuthorUserId in credited.CoAuthorUserIds)
        {
            topic.TopicAuthors.Add(new TopicAuthor
            {
                IsOwner = false,
                IsAuthor = true,
                ApplicationUserId = coAuthorUserId,
                TopicId = topic.Id,
            });
        }

        DbContext.Topics.Add(topic);

        return topic.Id;
    }
}
