using System.Collections;
using System.Globalization;
using System.Resources;
using RestaurantPOS.Web.Resources;

namespace RestaurantPOS.Web.Tests;

public sealed class ResourcesTests
{
    private static List<string> Keys(string culture)
    {
        var manager = new ResourceManager(typeof(UiText));
        var set = manager.GetResourceSet(new CultureInfo(culture), createIfNotExists: true, tryParents: false)!;
        return [.. set.Cast<DictionaryEntry>().Select(e => (string)e.Key).Order(StringComparer.Ordinal)];
    }

    [Fact]
    public void SpanishAndEnglish_HaveTheSameKeys() => Assert.Equal(Keys(""), Keys("es"));
}
