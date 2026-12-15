using System.Security.Claims;

namespace UretimTakibi.Application;

public static class ClaimsPrincipalExtensions
{
    public static bool HasAnyRole(this ClaimsPrincipal user, string roles)
    {
        foreach (var role in roles.Split(','))
        {
            if (user.IsInRole(role))
                return true;
        }
        return false;
    }
}
