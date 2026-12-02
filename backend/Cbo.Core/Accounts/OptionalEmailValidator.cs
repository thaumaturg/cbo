using System.ComponentModel.DataAnnotations;
using Cbo.Core.Domain;
using Microsoft.AspNetCore.Identity;

namespace Cbo.Core.Accounts;

/// <summary>
/// Email is optional. Identity's own email check (<see cref="UserOptions.RequireUniqueEmail"/>) also rejects a missing email,
/// so this replaces it: an email, when there is one, must be well formed and not belong to another account.
/// </summary>
public sealed class OptionalEmailValidator : IUserValidator<ApplicationUser>
{
    public async Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        string? email = await manager.GetEmailAsync(user);
        if (email is null)
            return IdentityResult.Success;

        if (!new EmailAddressAttribute().IsValid(email))
            return IdentityResult.Failed(manager.ErrorDescriber.InvalidEmail(email));

        ApplicationUser? owner = await manager.FindByEmailAsync(email);
        if (owner is not null && owner.Id != user.Id)
            return IdentityResult.Failed(manager.ErrorDescriber.DuplicateEmail(email));

        return IdentityResult.Success;
    }
}
