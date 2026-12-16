using NullVector.Core;

namespace NullVector.Core.Tests;

public sealed class ThemeCatalogTests
{
    [Fact]
    public void EveryTheme_ProvidesEveryRoleAndActionName()
    {
        foreach (var theme in ThemeCatalog.All)
        {
            foreach (var role in Enum.GetValues<RoleType>())
            {
                Assert.False(string.IsNullOrWhiteSpace(theme.Role(role)));
                Assert.False(string.IsNullOrWhiteSpace(theme.Ability(role)));
            }

            foreach (var action in Enum.GetValues<ActionType>())
                Assert.False(string.IsNullOrWhiteSpace(theme.Action(action)));
        }
    }

    [Fact]
    public void ThemeIds_AreUniqueAndFallbackIsNullVector()
    {
        Assert.Equal(ThemeCatalog.All.Count, ThemeCatalog.All.Select(theme => theme.Id).Distinct().Count());
        Assert.Equal(ThemeCatalog.NullVector, ThemeCatalog.Get("not-a-theme"));
        Assert.Equal(ThemeCatalog.SolarCourt, ThemeCatalog.Get("solar-court"));
    }
}
