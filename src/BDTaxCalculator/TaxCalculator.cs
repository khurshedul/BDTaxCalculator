namespace BDTaxCalculator;

public record TaxInput(decimal Salary, decimal OtherIncome, decimal Investment, decimal AlreadyPaid, decimal Threshold, bool NewTaxpayer);

public record SlabLine(string Slab, decimal Income, decimal Rate, decimal Tax);

public record TaxResult(
    decimal SalaryExemption,
    decimal TaxableIncome,
    List<SlabLine> Lines,
    decimal GrossTax,
    decimal Rebate,
    decimal MaxInvestment,
    decimal MinimumTax,
    decimal NetTax,
    decimal Payable);

public static class TaxCalculator
{
    static decimal Round(decimal value) => Math.Round(value, 0, MidpointRounding.AwayFromZero);

    public static TaxResult Calculate(TaxYear year, IReadOnlyList<Slab> slabs, TaxInput input)
    {
        var exemption = Round(Math.Min(input.Salary * year.SalaryExemptPercent / 100, year.SalaryExemptCap));
        var taxable = input.Salary - exemption + input.OtherIncome;

        var remaining = taxable;
        var taxFree = Math.Min(remaining, input.Threshold);
        var lines = new List<SlabLine> { new($"First {input.Threshold:N0}", taxFree, 0, 0) };
        remaining -= taxFree;

        foreach (var slab in slabs)
        {
            if (remaining <= 0)
                break;
            var income = slab.Amount is decimal size ? Math.Min(remaining, size) : remaining;
            var label = slab.Amount is decimal amount ? $"Next {amount:N0}" : "Rest";
            lines.Add(new SlabLine(label, income, slab.Rate, Round(income * slab.Rate / 100)));
            remaining -= income;
        }

        var grossTax = lines.Sum(l => l.Tax);
        var rebate = Round(Math.Min(Math.Min(
            input.Investment * year.RebateInvestmentPercent / 100,
            taxable * year.RebateIncomePercent / 100),
            year.RebateCap));
        var maxInvestment = year.RebateInvestmentPercent > 0
            ? Round(Math.Min(taxable * year.RebateIncomePercent / 100, year.RebateCap) * 100 / year.RebateInvestmentPercent)
            : 0;
        var minimumTax = taxable > input.Threshold
            ? (input.NewTaxpayer ? year.NewTaxpayerMinimumTax : year.MinimumTax)
            : 0;
        var netTax = Math.Max(grossTax - rebate, minimumTax);

        return new TaxResult(exemption, taxable, lines, grossTax, rebate, maxInvestment, minimumTax, netTax, netTax - input.AlreadyPaid);
    }
}
