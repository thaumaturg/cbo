using System;
using System.Linq;
using Cbo.Core.Topics;
using Cbo.Results;

namespace Cbo.UnitTests.Topics;

public class AuthorRulesTests
{
    [Fact]
    public void Authors_with_accounts_are_fine()
    {
        Assert.Empty(AuthorRules.CheckAccounts(
            [new AuthorAccount("anna", Guid.NewGuid()), new AuthorAccount("bob", Guid.NewGuid())]));
    }

    [Fact]
    public void A_username_without_an_account_is_reported_at_its_index_by_name()
    {
        FieldError error = Assert.Single(AuthorRules.CheckAccounts(
            [new AuthorAccount("anna", Guid.NewGuid()), new AuthorAccount("nobody", null)]));

        Assert.Equal("authors[1].username", error.Field);
        Assert.Equal("There's no account with the username 'nobody'.", error.Message);
    }

    [Fact]
    public void Every_problem_is_reported()
    {
        Assert.Equal(
            ["authors[0].username", "authors[2].username"],
            AuthorRules.CheckAccounts(
                [
                    new AuthorAccount("ghost", null),
                    new AuthorAccount("anna", Guid.NewGuid()),
                    new AuthorAccount("nobody", null),
                ]).Select(e => e.Field));
    }
}
