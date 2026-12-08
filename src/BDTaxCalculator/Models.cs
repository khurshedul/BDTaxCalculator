namespace BDTaxCalculator;

public class TaxYear
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public required decimal MinimumTax { get; set; }
    public required decimal NewTaxpayerMinimumTax { get; set; }
    public required decimal SalaryExemptPercent { get; set; }
    public required decimal SalaryExemptCap { get; set; }
    public required decimal RebateInvestmentPercent { get; set; }
    public required decimal RebateIncomePercent { get; set; }
    public required decimal RebateCap { get; set; }
    public required decimal DisabledDependentExtra { get; set; }

    public override string ToString() => Name;
}

public class Threshold
{
    public required string Category { get; set; }
    public required decimal Amount { get; set; }
}

public class Slab
{
    public decimal? Amount { get; set; }
    public required decimal Rate { get; set; }
}
