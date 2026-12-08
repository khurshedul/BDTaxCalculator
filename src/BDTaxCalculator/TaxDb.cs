using Microsoft.Data.Sqlite;

namespace BDTaxCalculator;

public class TaxDb
{
    readonly string _connectionString;

    public TaxDb(string path)
    {
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
    }

    SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    static SqliteCommand Command(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    public void EnsureCreated()
    {
        using var connection = Open();
        Command(connection, """
            create table if not exists tax_year (
                id integer primary key,
                name text not null unique,
                minimum_tax real not null,
                new_taxpayer_minimum_tax real not null,
                salary_exempt_percent real not null,
                salary_exempt_cap real not null,
                rebate_investment_percent real not null,
                rebate_income_percent real not null,
                rebate_cap real not null,
                disabled_dependent_extra real not null
            );
            create table if not exists threshold (
                tax_year_id integer not null references tax_year(id),
                category text not null,
                amount real not null,
                primary key (tax_year_id, category)
            );
            create table if not exists slab (
                tax_year_id integer not null references tax_year(id),
                seq integer not null,
                amount real,
                rate real not null,
                primary key (tax_year_id, seq)
            );
            """).ExecuteNonQuery();

        if ((long)Command(connection, "select count(*) from tax_year").ExecuteScalar()! == 0)
            Seed(connection);
    }

    static void Seed(SqliteConnection connection)
    {
        foreach (var name in new[] { "Income year 2025-26 (AY 2026-27)", "Income year 2026-27 (AY 2027-28)" })
        {
            var id = (long)Command(connection, """
                insert into tax_year (name, minimum_tax, new_taxpayer_minimum_tax, salary_exempt_percent, salary_exempt_cap,
                    rebate_investment_percent, rebate_income_percent, rebate_cap, disabled_dependent_extra)
                values ($name, 5000, 1000, 33.3333, 500000, 10, 3, 750000, 50000)
                returning id
                """, ("$name", name)).ExecuteScalar()!;

            Command(connection, """
                insert into threshold (tax_year_id, category, amount) values
                    ($id, 'General', 400000),
                    ($id, 'Woman / Age 65+', 450000),
                    ($id, 'Person with disability', 525000),
                    ($id, 'Third gender', 525000),
                    ($id, 'War-wounded gazetted freedom fighter', 550000);
                insert into slab (tax_year_id, seq, amount, rate) values
                    ($id, 1, 300000, 10),
                    ($id, 2, 400000, 15),
                    ($id, 3, 500000, 20),
                    ($id, 4, 2000000, 25),
                    ($id, 5, null, 30);
                """, ("$id", id)).ExecuteNonQuery();
        }
    }

    public List<TaxYear> GetYears()
    {
        using var connection = Open();
        using var reader = Command(connection, """
            select id, name, minimum_tax, new_taxpayer_minimum_tax, salary_exempt_percent, salary_exempt_cap,
                   rebate_investment_percent, rebate_income_percent, rebate_cap, disabled_dependent_extra
            from tax_year
            order by name
            """).ExecuteReader();
        var years = new List<TaxYear>();
        while (reader.Read())
            years.Add(new TaxYear
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                MinimumTax = reader.GetDecimal(2),
                NewTaxpayerMinimumTax = reader.GetDecimal(3),
                SalaryExemptPercent = reader.GetDecimal(4),
                SalaryExemptCap = reader.GetDecimal(5),
                RebateInvestmentPercent = reader.GetDecimal(6),
                RebateIncomePercent = reader.GetDecimal(7),
                RebateCap = reader.GetDecimal(8),
                DisabledDependentExtra = reader.GetDecimal(9),
            });
        return years;
    }

    public List<Threshold> GetThresholds(long yearId)
    {
        using var connection = Open();
        using var reader = Command(connection,
            "select category, amount from threshold where tax_year_id = $id order by amount, category",
            ("$id", yearId)).ExecuteReader();
        var thresholds = new List<Threshold>();
        while (reader.Read())
            thresholds.Add(new Threshold { Category = reader.GetString(0), Amount = reader.GetDecimal(1) });
        return thresholds;
    }

    public List<Slab> GetSlabs(long yearId)
    {
        using var connection = Open();
        using var reader = Command(connection,
            "select amount, rate from slab where tax_year_id = $id order by seq",
            ("$id", yearId)).ExecuteReader();
        var slabs = new List<Slab>();
        while (reader.Read())
            slabs.Add(new Slab { Amount = reader.IsDBNull(0) ? null : reader.GetDecimal(0), Rate = reader.GetDecimal(1) });
        return slabs;
    }

    public void ReplaceAll(IEnumerable<FirebaseYear> years)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Command(connection, "delete from slab; delete from threshold; delete from tax_year;").ExecuteNonQuery();

        foreach (var year in years)
        {
            var id = (long)Command(connection, """
                insert into tax_year (name, minimum_tax, new_taxpayer_minimum_tax, salary_exempt_percent, salary_exempt_cap,
                    rebate_investment_percent, rebate_income_percent, rebate_cap, disabled_dependent_extra)
                values ($name, $minimumTax, $newTaxpayerMinimumTax, $salaryExemptPercent, $salaryExemptCap,
                    $rebateInvestmentPercent, $rebateIncomePercent, $rebateCap, $disabledDependentExtra)
                returning id
                """,
                ("$name", year.Name),
                ("$minimumTax", year.MinimumTax),
                ("$newTaxpayerMinimumTax", year.NewTaxpayerMinimumTax),
                ("$salaryExemptPercent", year.SalaryExemptPercent),
                ("$salaryExemptCap", year.SalaryExemptCap),
                ("$rebateInvestmentPercent", year.RebateInvestmentPercent),
                ("$rebateIncomePercent", year.RebateIncomePercent),
                ("$rebateCap", year.RebateCap),
                ("$disabledDependentExtra", year.DisabledDependentExtra)).ExecuteScalar()!;

            foreach (var threshold in year.Thresholds)
                Command(connection, "insert into threshold (tax_year_id, category, amount) values ($id, $category, $amount)",
                    ("$id", id), ("$category", threshold.Category.Trim()), ("$amount", threshold.Amount)).ExecuteNonQuery();

            var seq = 1;
            foreach (var slab in year.Slabs)
                Command(connection, "insert into slab (tax_year_id, seq, amount, rate) values ($id, $seq, $amount, $rate)",
                    ("$id", id), ("$seq", seq++), ("$amount", slab.Amount), ("$rate", slab.Rate)).ExecuteNonQuery();
        }

        transaction.Commit();
    }
}
