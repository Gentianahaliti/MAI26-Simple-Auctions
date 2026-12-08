namespace SimpleAuctions.Rules;

public static class VehicleCategoryRules
{
    private static readonly IReadOnlyDictionary<string, string> DatabaseCategories =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Bilar"] = "bilar",
            ["Personbil"] = "personbil",
            ["Yrkesfordon"] = "yrkesfordon",
            ["Sportbil"] = "sportbilar"
        };

    private static readonly IReadOnlyDictionary<string, string> ApiCategories =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bilar"] = "Bilar",
            ["personbil"] = "Personbil",
            ["yrkesfordon"] = "Yrkesfordon",
            ["sportbilar"] = "Sportbil"
        };

    public static bool TryGetDatabaseCategory(string? category, out string databaseCategory)
    {
        if (category is not null
            && DatabaseCategories.TryGetValue(category.Trim(), out string? normalizedCategory))
        {
            databaseCategory = normalizedCategory;
            return true;
        }

        databaseCategory = string.Empty;
        return false;
    }

    public static string GetApiCategory(string databaseCategory) =>
        ApiCategories.TryGetValue(databaseCategory, out string? category)
            ? category
            : throw new InvalidOperationException(
                $"Unsupported vehicle category '{databaseCategory}' in the database.");
}
