using Microsoft.AspNetCore.Components;

namespace Vendora.Web.Components.UI.Navigation;

public static class LoginLink
{
    /// <summary>The sign-in page, with a way back to the current page. The home page is the default, so it is left out.</summary>
    public static string For(NavigationManager navigation)
    {
        var here = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        return here == "/" ? "/login" : $"/login?returnUrl={Uri.EscapeDataString(here)}";
    }
}
