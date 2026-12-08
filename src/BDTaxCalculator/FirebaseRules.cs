using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace BDTaxCalculator;

public class FirebaseYear : TaxYear
{
    public required List<Threshold> Thresholds { get; set; }
    public required List<Slab> Slabs { get; set; }
}

public static class FirebaseRules
{
    public static readonly string DatabaseUrl = "https://bdtaxcalculator-583ce-default-rtdb.firebaseio.com";

    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static async Task<List<FirebaseYear>> FetchAsync(HttpClient http)
    {
        var json = await http.GetStringAsync($"{DatabaseUrl.TrimEnd('/')}/taxRules/years.json");
        return Parse(json);
    }

    public static List<FirebaseYear> Parse(string json)
    {
        var years = JsonSerializer.Deserialize<Dictionary<string, FirebaseYear>>(json, JsonOptions)
            ?? throw new InvalidDataException("No tax rules found at taxRules/years.");
        if (years.Count == 0)
            throw new InvalidDataException("No tax rules found at taxRules/years.");
        foreach (var (key, year) in years)
        {
            var error = Validate(year);
            if (error != null)
                throw new InvalidDataException($"Year '{key}': {error}");
        }
        if (years.Values.Select(y => y.Name).Distinct().Count() != years.Count)
            throw new InvalidDataException("Two years have the same name.");
        return years.Values.ToList();
    }

    static string? Validate(FirebaseYear year)
    {
        if (string.IsNullOrWhiteSpace(year.Name))
            return "name is required.";
        decimal[] amounts = [year.MinimumTax, year.NewTaxpayerMinimumTax, year.SalaryExemptCap, year.RebateCap, year.DisabledDependentExtra];
        if (amounts.Any(a => a < 0))
            return "amounts cannot be negative.";
        decimal[] percents = [year.SalaryExemptPercent, year.RebateInvestmentPercent, year.RebateIncomePercent];
        if (percents.Any(p => p < 0 || p > 100))
            return "percentages must be between 0 and 100.";

        if (year.Thresholds.Count == 0 || year.Thresholds.Any(t => t is null))
            return "thresholds list is empty or has a gap.";
        if (year.Thresholds.Any(t => string.IsNullOrWhiteSpace(t.Category) || t.Amount < 0))
            return "every threshold needs a category and a non-negative amount.";
        if (year.Thresholds.Select(t => t.Category.Trim()).Distinct().Count() != year.Thresholds.Count)
            return "threshold categories must be unique.";

        if (year.Slabs.Count == 0 || year.Slabs.Any(s => s is null))
            return "slabs list is empty or has a gap.";
        if (year.Slabs[^1].Amount != null)
            return "the last slab must have no amount (it covers the rest of the income).";
        if (year.Slabs.Take(year.Slabs.Count - 1).Any(s => s.Amount is not > 0))
            return "every slab except the last needs an amount greater than 0.";
        if (year.Slabs.Any(s => s.Rate < 0 || s.Rate > 100))
            return "slab rates must be between 0 and 100.";
        return null;
    }
}
