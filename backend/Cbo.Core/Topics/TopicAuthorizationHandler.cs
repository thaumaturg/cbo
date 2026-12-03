using System.Security.Claims;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Topics;

public class TopicAuthorizationHandler(
    CboDbContext dbContext) : AuthorizationHandler<OperationAuthorizationRequirement, Topic>
{
    private readonly CboDbContext _dbContext = dbContext;

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        Topic resource)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId))
            return;

        TopicAuthor? topicAuthor = await _dbContext.TopicAuthors
            .AsNoTracking()
            .FirstOrDefaultAsync(ta => ta.ApplicationUserId == userId && ta.TopicId == resource.Id);

        // Every author row may read the topic, so co-authors can view what they're credited with
        if (requirement.Name == TopicOperations.Read.Name)
        {
            if (topicAuthor is not null)
            {
                context.Succeed(requirement);
            }
        }
        else if (requirement.Name == TopicOperations.Update.Name ||
            requirement.Name == TopicOperations.Delete.Name)
        {
            if (topicAuthor is not null && topicAuthor.IsOwner)
            {
                context.Succeed(requirement);
            }
        }
    }
}
