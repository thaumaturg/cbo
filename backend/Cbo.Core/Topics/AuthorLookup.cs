using Cbo.Core.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Topics;

/// <summary>
/// An author username of a create or update topic request, with the account it belongs to.
/// <paramref name="UserId"/> is null when no account has the username.
/// </summary>
internal sealed record AuthorAccount(string Username, Guid? UserId);

/// <summary>
/// The authors of a create or update topic request, split into whether the owner is one of them and the others.
/// </summary>
internal sealed record CreditedAuthors(bool OwnerIsAuthor, IReadOnlyList<Guid> CoAuthorUserIds)
{
    /// <summary>
    /// Splits <paramref name="authors"/>, which must all have resolved to an account (see
    /// <see cref="AuthorRules.CheckAccounts"/>), around <paramref name="ownerId"/>.
    /// </summary>
    public static CreditedAuthors Split(IReadOnlyList<AuthorAccount> authors, Guid ownerId)
    {
        List<Guid> userIds = authors.Select(a => a.UserId!.Value).ToList();
        return new CreditedAuthors(userIds.Contains(ownerId), userIds.Where(id => id != ownerId).ToList());
    }
}

/// <summary>
/// Resolves the author usernames of a create or update topic request to accounts, ready for
/// <see cref="AuthorRules.CheckAccounts"/>.
/// </summary>
internal static class AuthorLookup
{
    /// <summary>
    /// Looks every username up in one query, keeping the request's order. Usernames compare the way Identity
    /// compares them (normalized), so "Bob" and "bob" are the same account.
    /// </summary>
    public static async Task<List<AuthorAccount>> LookUpAsync(
        CboDbContext dbContext,
        ILookupNormalizer lookupNormalizer,
        IReadOnlyList<string> usernames,
        CancellationToken cancellationToken)
    {
        // The request validators make sure every username is given, so none normalizes to null
        List<string> normalizedUsernames = usernames.Select(u => lookupNormalizer.NormalizeName(u)!).ToList();

        List<string> namesToFind = normalizedUsernames.Distinct().ToList();
        Dictionary<string, Guid> userIdsByNormalizedUsername = namesToFind.Count == 0
            ? []
            : await dbContext.ApplicationUsers
                .AsNoTracking()
                .Where(u => namesToFind.Contains(u.NormalizedUserName!))
                .ToDictionaryAsync(u => u.NormalizedUserName!, u => u.Id, cancellationToken);

        return usernames
            .Select((username, i) =>
            {
                Guid? userId = userIdsByNormalizedUsername.TryGetValue(normalizedUsernames[i], out Guid id) ? id : null;
                return new AuthorAccount(username, userId);
            })
            .ToList();
    }
}
