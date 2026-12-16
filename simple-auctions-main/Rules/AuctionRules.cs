namespace SimpleAuctions.Rules;

public static class AuctionRules
{
    public static string? ValidateTimes(DateTimeOffset? startTime, DateTimeOffset endTime)
    {
        if (startTime is null)
            return "Start time is required.";

        if (startTime >= endTime)
            return "Start time must be before end time.";

        return null;
    }
    public const int NameMaxLength = 200;

    // NAH - Rule 12: Name must be within 1–200 characters long after trim.
    public static string? ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Name is required.";
        if (name.Trim().Length > NameMaxLength)
            return $"Name must be at most {NameMaxLength} characters.";
        return null;
    }

    // NAH - Rule 13: End time has to be in the future
    // True if end time is later than now, otherwise false
    public static bool IsEndTimeInFuture(DateTimeOffset endTime, DateTimeOffset now)
    {
        if (endTime > now)
            return true;
        else return false;
    }

    // Rule B2: Start price is required, greater than 0, and has at most two decimals.
    // Returns null when the start price is valid, otherwise an error message.
    public static string? ValidateStartPrice(decimal? startPrice)
    {
        // The start price is missing
        if (startPrice is null)
            return "Start price is required.";

        // The start price is 0 or less
        if (startPrice.Value <= 0)
            return "Start price must be greater than 0.";

        // Rounding to two decimals changes the value, so it has more than two decimals
        decimal roundedPrice = decimal.Round(startPrice.Value, 2);
        if (roundedPrice != startPrice.Value)
            return "Start price must have at most two decimals.";

        return null;
    }

    // Rule B1: the max length of the description. Same as the column vehicles.description, VARCHAR(2000).
    public const int DescriptionMaxLength = 2000;

    // Rule B1: Description is required, and at most 2000 characters after trim.
    // Returns null when the description is valid, otherwise an error message.
    public static string? ValidateDescription(string? description)
    {
        // The description is missing (null), empty ("") or only spaces ("   ")
        if (string.IsNullOrWhiteSpace(description))
            return "Description is required.";

        // Trim removes spaces before and after, so they are not counted
        string trimmedDescription = description.Trim();
        if (trimmedDescription.Length > DescriptionMaxLength)
            return $"Description must be at most {DescriptionMaxLength} characters.";

        return null;
    }

    // Rule B5: the max length of the model. Same as the column vehicles.model, VARCHAR(100).
    public const int ModelMaxLength = 100;

    // Rule B5: Model is required, and at most 100 characters after trim.
    // Returns null when the model is valid, otherwise an error message.
    public static string? ValidateModel(string? model)
    {
        // The model is missing (null), empty ("") or only spaces ("   ")
        if (string.IsNullOrWhiteSpace(model))
            return "Model is required.";

        // Trim removes spaces before and after, so they are not counted
        string trimmedModel = model.Trim();
        if (trimmedModel.Length > ModelMaxLength)
            return $"Model must be at most {ModelMaxLength} characters.";
            
        return null;
    }

    // Rule B6: the lowest allowed year. The highest allowed year is next year (see ValidateYear).
    public const int YearMin = 1900;

    // Rule B6: Year is required and must be between 1900 and next year.
    // New model years are sold the year before, so next year is allowed.
    // "now" is a parameter, so that the tests can use a fixed date.
    // Returns null when the year is valid, otherwise an error message.
    public static string? ValidateYear(int? year, DateTimeOffset now)
    {
        // The year is missing
        if (year is null)
            return "Year is required.";
            
        // The highest allowed year is next year, e.g. 2027 when it is 2026
        int yearMax = now.Year + 1;

        // The year is before the min or after the max. Both boundaries are allowed.
        if (year.Value < YearMin || year.Value > yearMax)
            return $"Year must be between {YearMin} and {yearMax}.";

        return null;
    }

    // F2: en auktion kan bara avbrytas om den varken är avbruten eller avslutad.
    // Avslutad när nu >= sluttid. Ej påbörjade och pågående auktioner kan avbrytas.
    public static bool CanBeCancelled(DateTimeOffset endTime, DateTimeOffset? cancelledAt, DateTimeOffset now) =>
        cancelledAt is null && now < endTime;

    // C1: Exakt en status: cancelled, upcoming, active eller ended
    public static string GetStatus(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        DateTimeOffset? cancelledAt,
        DateTimeOffset now)
    {
        if (cancelledAt is not null)
            return "cancelled";
        if (now < startTime)
            return "upcoming";
        if (now < endTime)
            return "active";
        return "ended";
    }
}


