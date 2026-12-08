# BD Income Tax Calculator

A small Windows desktop app to estimate Bangladesh individual income tax. Use it to check your figures before filing the e-Return.

> **Not an official NBR tool.** The figures are an estimate. Check the final amounts in the e-Return before you submit.

## What you can use it for

- **Estimate your yearly tax** from salary, other income and investment.
- **See tax slab by slab:** how much income falls in each slab and the tax on it.
- **Plan your investment rebate:** shows the maximum amount you can invest for rebate and how much more you can still invest.
- **Check minimum tax:** applies the general or new-taxpayer minimum tax when it is higher.
- **Know what is left to pay:** subtract tax already paid (AIT/TDS) to see tax payable or refundable.
- **Monthly figure:** net tax divided by 12, useful for monthly salary deduction.
- **Different taxpayer categories:** general, woman / age 65+, person with disability, third gender, war-wounded gazetted freedom fighter, and the extra threshold for a parent of a disabled dependent.
- **Compare income years:** rules for income year 2025-26 and 2026-27.

## How it works

- Salary exemption: one-third of salary, up to Tk 5,00,000.
- Taxable income = salary − exemption + other income.
- Investment rebate = lowest of 10% of investment, 3% of taxable income, or Tk 7,50,000.
- Net tax = gross tax − rebate, but not less than the minimum tax.

Tax rules (thresholds, slabs, rebate and minimum tax) are loaded from Firebase when the app starts, so they can be updated without a new release. The last loaded rules are saved locally, so the app also works offline.

## Download and run

1. Download `BDTaxCalculator.exe` from [Releases](https://github.com/khurshedul/BDTaxCalculator/releases).
2. Double-click to run. No install and no .NET needed.
3. If Windows shows "Windows protected your PC", click **More info → Run anyway** (the exe is not code-signed).

Requires Windows 10 or 11 (64-bit).

## Build from source

Requires the .NET 8 SDK.

```powershell
dotnet test
dotnet publish src\BDTaxCalculator -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

Built with C# WPF (.NET 8), SQLite and Firebase Realtime Database.
