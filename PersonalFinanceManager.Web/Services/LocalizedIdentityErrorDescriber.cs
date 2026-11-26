using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace PersonalFinanceManager.Web.Services;

// Identity's own error messages (password rules, an email already in use…), translated (D-91).
// Only the ones this app can show; the rest keep Identity's English text
public class LocalizedIdentityErrorDescriber(IStringLocalizer<SharedResource> L) : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = L["Passwords must be at least {0} characters.", length] };

    public override IdentityError PasswordRequiresUpper() =>
        new() { Code = nameof(PasswordRequiresUpper), Description = L["Passwords must have at least one uppercase letter ('A'-'Z')."] };

    public override IdentityError PasswordRequiresLower() =>
        new() { Code = nameof(PasswordRequiresLower), Description = L["Passwords must have at least one lowercase letter ('a'-'z')."] };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = L["Passwords must have at least one digit ('0'-'9')."] };

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = L["Passwords must have at least one symbol, such as - or !."] };

    public override IdentityError PasswordMismatch() =>
        new() { Code = nameof(PasswordMismatch), Description = L["That password isn't right."] };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = L["An account with the email {0} already exists.", userName] };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = L["An account with the email {0} already exists.", email] };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = L["Enter a valid email address."] };
}
