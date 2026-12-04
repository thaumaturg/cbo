using Cbo.Results;

namespace Cbo.Core.Topics;

/// <summary>
/// The author checks that need the accounts, run by the create and update handlers after
/// <see cref="AuthorLookup"/>. The request validators have already made sure each username is given once.
/// </summary>
internal static class AuthorRules
{
    /// <summary>
    /// Each author must have an account. The owner's is one of them when the owner wrote the topic. Returns field
    /// errors keyed by <c>authors[i].username</c>; empty when every author is fine.
    /// </summary>
    public static IReadOnlyList<FieldError> CheckAccounts(IReadOnlyList<AuthorAccount> authors)
    {
        List<FieldError> errors = [];

        for (int i = 0; i < authors.Count; i++)
        {
            AuthorAccount author = authors[i];
            if (author.UserId is null)
                errors.Add(new FieldError($"authors[{i}].username", $"There's no account with the username '{author.Username}'."));
        }

        return errors;
    }
}
