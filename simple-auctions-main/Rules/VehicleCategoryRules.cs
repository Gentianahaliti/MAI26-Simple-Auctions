namespace SimpleAuctions.Rules;

public static class VehicleCategoryRules
{
    private static readonly IReadOnlyDictionary<string, string> Categories =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Bilar"] = "bilar",
            ["Yrkesfordon"] = "yrkesfordon",
            ["Sportbil"] = "sportbilar",
            ["Personbil"] = "personbil"
        };

    public static bool TryGetDatabaseCategory(string? category, out string databaseCategory)
    {
        if (category is not null && Categories.TryGetValue(category.Trim(), out var value))
        {
            databaseCategory = value;
            return true;
        }

        databaseCategory = string.Empty;
        return false;
    }

    public static string GetApiCategory(string databaseCategory) => databaseCategory switch
    {
        "bilar" => "Bilar",
        "yrkesfordon" => "Yrkesfordon",
        "sportbilar" => "Sportbil",
        "personbil" => "Personbil",
        _ => throw new InvalidOperationException($"Unsupported vehicle category '{databaseCategory}' in the database.")
    };
}
