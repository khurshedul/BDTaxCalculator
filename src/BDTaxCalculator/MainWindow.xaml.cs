using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace BDTaxCalculator;

public partial class MainWindow : Window
{
    readonly TaxDb _db;
    List<Slab> _slabs = new();

    public MainWindow()
    {
        InitializeComponent();
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BDTaxCalculator");
        Directory.CreateDirectory(folder);
        _db = new TaxDb(Path.Combine(folder, "tax.db"));
        _db.EnsureCreated();
        LoadYears();
    }

    void LoadYears()
    {
        var years = _db.GetYears();
        YearBox.ItemsSource = years;
        YearBox.SelectedIndex = years.Count - 1;

        var ruleYears = _db.GetYears();
        RulesYearBox.ItemsSource = ruleYears;
        RulesYearBox.SelectedIndex = ruleYears.Count - 1;
    }

    void YearBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        LinesGrid.ItemsSource = null;
        SummaryText.Text = "";
        if (YearBox.SelectedItem is not TaxYear year)
            return;
        CategoryBox.ItemsSource = _db.GetThresholds(year.Id);
        CategoryBox.SelectedIndex = 0;
        _slabs = _db.GetSlabs(year.Id);
    }

    void Calculate_Click(object sender, RoutedEventArgs e)
    {
        if (YearBox.SelectedItem is not TaxYear year || CategoryBox.SelectedItem is not Threshold category)
            return;
        if (!TryReadAmount(SalaryBox, "Salary", out var salary)
            || !TryReadAmount(OtherIncomeBox, "Other income", out var otherIncome)
            || !TryReadAmount(InvestmentBox, "Investment", out var investment)
            || !TryReadAmount(AlreadyPaidBox, "Tax already paid", out var alreadyPaid))
            return;

        var threshold = category.Amount + (DisabledDependentBox.IsChecked == true ? year.DisabledDependentExtra : 0);
        var result = TaxCalculator.Calculate(year, _slabs,
            new TaxInput(salary, otherIncome, investment, alreadyPaid, threshold, NewTaxpayerBox.IsChecked == true));

        LinesGrid.ItemsSource = result.Lines;
        SummaryText.Text = string.Join("\n",
            Row("Salary exemption", result.SalaryExemption),
            Row("Taxable income", result.TaxableIncome),
            Row("Tax on slabs", result.GrossTax),
            Row("Max investable amount", result.MaxInvestment),
            Row("Can still invest", Math.Max(result.MaxInvestment - investment, 0)),
            Row("Investment rebate", -result.Rebate),
            Row("Minimum tax", result.MinimumTax),
            Row("Net tax liability", result.NetTax),
            Row("Already paid", -alreadyPaid),
            Row(result.Payable >= 0 ? "Tax payable" : "Refundable", Math.Abs(result.Payable)),
            Row("Monthly (net tax / 12)", Math.Round(result.NetTax / 12, 0, MidpointRounding.AwayFromZero)));
    }

    static string Row(string label, decimal value) => $"{label,-24}{value,16:N0}";

    static bool TryReadAmount(TextBox box, string label, out decimal value)
    {
        var text = box.Text.Trim();
        if (text == "")
        {
            value = 0;
            return true;
        }
        if (decimal.TryParse(text, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value))
            return true;
        MessageBox.Show($"{label}: enter a positive number.", "Invalid input", MessageBoxButton.OK, MessageBoxImage.Warning);
        box.Focus();
        return false;
    }

    void RulesYearBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RulesYearBox.SelectedItem is not TaxYear year)
            return;
        RulesPanel.DataContext = year;
        ThresholdGrid.ItemsSource = _db.GetThresholds(year.Id);
        SlabGrid.ItemsSource = _db.GetSlabs(year.Id);
    }

    async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (FirebaseRules.DatabaseUrl == "")
        {
            StatusText.Text = "Firebase URL is not set. Using saved rules.";
            return;
        }
        StatusText.Text = "Loading tax rules from Firebase...";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var years = await FirebaseRules.FetchAsync(http);
            _db.ReplaceAll(years);
            LoadYears();
            StatusText.Text = $"Tax rules loaded from Firebase at {DateTime.Now:t}.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException or JsonException)
        {
            StatusText.Text = $"Could not load rules from Firebase ({ex.Message}). Using saved rules.";
        }
    }
}
