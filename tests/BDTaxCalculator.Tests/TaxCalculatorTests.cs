using BDTaxCalculator;

namespace BDTaxCalculator.Tests;

public class TaxCalculatorTests : IDisposable
{
    readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"bdtax-{Guid.NewGuid()}.db");
    readonly TaxDb _db;
    readonly TaxYear _year;
    readonly List<Slab> _slabs;

    public TaxCalculatorTests()
    {
        _db = new TaxDb(_dbPath);
        _db.EnsureCreated();
        _year = _db.GetYears().Single(y => y.Name.StartsWith("Income year 2026-27"));
        _slabs = _db.GetSlabs(_year.Id);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    TaxResult Calc(decimal salary = 0, decimal other = 0, decimal investment = 0, decimal paid = 0, decimal threshold = 400000, bool newTaxpayer = false)
        => TaxCalculator.Calculate(_year, _slabs, new TaxInput(salary, other, investment, paid, threshold, newTaxpayer));

    [Fact]
    public void Seed_creates_two_years_with_rules()
    {
        Assert.Equal(2, _db.GetYears().Count);
        Assert.Equal(5, _db.GetThresholds(_year.Id).Count);
        Assert.Equal(5, _slabs.Count);
        Assert.Null(_slabs[^1].Amount);
        _db.EnsureCreated();
        Assert.Equal(2, _db.GetYears().Count);
    }

    [Fact]
    public void Salary_uses_one_third_exemption_and_slabs()
    {
        var r = Calc(salary: 1_200_000);
        Assert.Equal(400_000, r.SalaryExemption);
        Assert.Equal(800_000, r.TaxableIncome);
        Assert.Equal(45_000, r.GrossTax);
        Assert.Equal(45_000, r.NetTax);
    }

    [Fact]
    public void Salary_exemption_is_capped()
    {
        Assert.Equal(500_000, Calc(salary: 3_000_000).SalaryExemption);
    }

    [Fact]
    public void Investment_rebate_takes_lowest_limit()
    {
        var r = Calc(salary: 1_200_000, investment: 200_000);
        Assert.Equal(20_000, r.Rebate);
        Assert.Equal(25_000, r.NetTax);

        Assert.Equal(24_000, Calc(salary: 1_200_000, investment: 1_000_000).Rebate);
    }

    [Fact]
    public void Max_investable_amount_gives_full_rebate()
    {
        var r = Calc(salary: 1_200_000);
        Assert.Equal(240_000, r.MaxInvestment);
        Assert.Equal(24_000, Calc(salary: 1_200_000, investment: r.MaxInvestment).Rebate);

        Assert.Equal(7_500_000, Calc(other: 50_000_000).MaxInvestment);
    }

    [Fact]
    public void Minimum_tax_applies_only_above_threshold()
    {
        Assert.Equal(0, Calc(salary: 600_000).NetTax);
        Assert.Equal(5_000, Calc(salary: 615_000).NetTax);
        Assert.Equal(1_000, Calc(salary: 615_000, newTaxpayer: true).NetTax);
    }

    [Fact]
    public void High_income_reaches_top_slab()
    {
        var r = Calc(other: 5_000_000, paid: 100_000);
        Assert.Equal(1_110_000, r.GrossTax);
        Assert.Equal(1_010_000, r.Payable);
    }

    static string ShippedYearsJson()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText("taxRules.json"));
        return doc.RootElement.GetProperty("taxRules").GetProperty("years").GetRawText();
    }

    [Fact]
    public void Shipped_firebase_json_is_valid_and_replaces_local_rules()
    {
        var years = FirebaseRules.Parse(ShippedYearsJson());
        years[1].Slabs[0].Rate = 5;
        years.RemoveAt(0);

        _db.ReplaceAll(years);

        var saved = _db.GetYears().Single();
        Assert.Equal("Income year 2026-27 (AY 2027-28)", saved.Name);
        Assert.Equal(500_000, saved.SalaryExemptCap);
        Assert.Equal(5, _db.GetThresholds(saved.Id).Count);
        var slabs = _db.GetSlabs(saved.Id);
        Assert.Equal(5, slabs[0].Rate);
        Assert.Null(slabs[^1].Amount);
    }

    [Fact]
    public void Missing_field_is_rejected()
    {
        var json = ShippedYearsJson().Replace("\"minimumTax\": 5000,", "");
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => FirebaseRules.Parse(json));
    }

    [Fact]
    public void Bad_slabs_are_rejected()
    {
        var json = ShippedYearsJson().Replace("{ \"rate\": 30 }", "{ \"amount\": 100, \"rate\": 30 }");
        Assert.Throws<InvalidDataException>(() => FirebaseRules.Parse(json));
        Assert.Throws<InvalidDataException>(() => FirebaseRules.Parse("null"));
    }
}
