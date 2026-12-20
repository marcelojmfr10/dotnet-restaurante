using System.Collections;
using System.Globalization;
using System.Resources;
using RestaurantPOS.Application.Resources;

namespace RestaurantPOS.Application.Tests;

public class MessagesResourceTests
{
    private static readonly ResourceManager Manager = new(typeof(Messages));

    // El inglés es el recurso neutral (cultura invariante, cadena vacía).
    private static Dictionary<string, string> Load(string culture)
    {
        var set = Manager.GetResourceSet(CultureInfo.GetCultureInfo(culture), createIfNotExists: true, tryParents: false)
            ?? throw new InvalidOperationException($"No resources for '{culture}'.");
        return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    [Fact]
    public void Spanish_HasSameKeysAsEnglish()
    {
        var en = Load("");
        var es = Load("es");

        Assert.Equal(en.Keys.Order(), es.Keys.Order());
    }

    [Fact]
    public void AllMessages_AreNotEmpty()
    {
        foreach (var culture in new[] { "", "es" })
        {
            Assert.All(Load(culture), pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value), $"{culture}:{pair.Key}"));
        }
    }
}

