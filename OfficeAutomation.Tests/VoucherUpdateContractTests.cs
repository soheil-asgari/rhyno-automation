using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Controllers.Financial;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Finance.Application;
using OfficeAutomation.Modules.Finance.Domain;
using OfficeAutomation.Modules.Finance.Infrastructure.Persistence;
using Xunit;

namespace OfficeAutomation.Tests;

/// <summary>
/// Integration tests for the voucher create/update API contract:
/// POST /api/vouchers/save creates; PUT /api/vouchers/{id} updates in place.
/// </summary>
public sealed class VoucherUpdateContractTests
{
    private static FinanceDbContext CreateContext(string databaseName)
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseInMemoryDatabase(databaseName)
            .EnableSensitiveDataLogging()
            .Options;
        return new FinanceDbContext(options);
    }

    private static VouchersController CreateController(FinanceDbContext context, string? userName = "tester")
    {
        var controller = new VouchersController(context, new FinanceLedgerService(context));
        if (userName != null)
        {
            var claims = new List<Claim> { new(ClaimTypes.Name, userName) };
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
            };
        }
        return controller;
    }

    private static async Task<ContractSeed> SeedAsync(FinanceDbContext context, int year = 2025)
    {
        var fiscalYear = new FiscalYear
        {
            YearName = year.ToString(),
            StartDate = new DateTime(year, 1, 1),
            EndDate = new DateTime(year, 12, 31)
        };
        // (Seeded years are Gregorian; Jalali dates in tests map into them.)
        var journalType = new JournalType { Code = JournalTypeCodes.General, Name = "General", IsActive = true };
        var assets = new AccountGroup { Code = "1", Name = "Assets", Nature = AccountNature.Debit };
        var liabilities = new AccountGroup { Code = "2", Name = "Liabilities", Nature = AccountNature.Credit };
        var cashGeneral = new GeneralAccount { Code = "110", Name = "Cash", AccountGroup = assets, Nature = AccountNature.Debit, IsActive = true };
        var payableGeneral = new GeneralAccount { Code = "210", Name = "Payable", AccountGroup = liabilities, Nature = AccountNature.Credit, IsActive = true };
        var cash = new SubsidiaryAccount { Code = "110201", Name = "Main Cash", SystemKey = "CT_CASH", GeneralAccount = cashGeneral, Nature = AccountNature.Debit, IsActive = true };
        var payable = new SubsidiaryAccount { Code = "210201", Name = "Main Payable", SystemKey = "CT_PAY", GeneralAccount = payableGeneral, Nature = AccountNature.Credit, IsActive = true };

        context.FiscalYears.Add(fiscalYear);
        context.JournalTypes.Add(journalType);
        context.AccountGroups.AddRange(assets, liabilities);
        context.GeneralAccounts.AddRange(cashGeneral, payableGeneral);
        context.SubsidiaryAccounts.AddRange(cash, payable);
        await context.SaveChangesAsync();
        return new ContractSeed(fiscalYear.Id, journalType.Id, cash.Id, payable.Id);
    }

    // Jalali 1404/03/15 == Gregorian 2025-06-05; fiscal years are seeded in Gregorian.
    private static SaveVoucherRequest BalancedRequest(ContractSeed seed, decimal amount = 250m, string date = "1404/03/15") => new()
    {
        VoucherDate = date,
        JournalTypeId = seed.JournalTypeId,
        Description = "contract test voucher",
        Lines =
        [
            new VoucherLineRequest { SubsidiaryAccountId = seed.CashAccountId, DebitAmount = amount, CreditAmount = 0m, Narration = "debit side" },
            new VoucherLineRequest { SubsidiaryAccountId = seed.PayableAccountId, DebitAmount = 0m, CreditAmount = amount, Narration = "credit side" }
        ]
    };

    [Fact]
    public async Task Save_CreatesNewVoucher_AndReturnsIdentity()
    {
        using var context = CreateContext(nameof(Save_CreatesNewVoucher_AndReturnsIdentity));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var result = await controller.Save(BalancedRequest(seed));

        var ok = Assert.IsType<OkObjectResult>(result);
        var id = (int)(ok.Value!.GetType().GetProperty("id")!.GetValue(ok.Value)!);
        Assert.True(id > 0);

        var persisted = await context.VoucherHeaders.Include(v => v.Lines).SingleAsync(v => v.Id == id);
        Assert.Equal(2, persisted.Lines.Count);
        Assert.Equal(VoucherStatus.Draft, persisted.Status);
        Assert.Equal("tester", persisted.IssuedBy);
        Assert.Equal(250m, persisted.TotalDebits);
        Assert.Equal(250m, persisted.TotalCredits);
    }

    [Fact]
    public async Task Update_ExistingVoucher_PreservesIdAndDoesNotDuplicate()
    {
        using var context = CreateContext(nameof(Update_ExistingVoucher_PreservesIdAndDoesNotDuplicate));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var createResult = Assert.IsType<OkObjectResult>(await controller.Save(BalancedRequest(seed)));
        var createdId = (int)(createResult.Value!.GetType().GetProperty("id")!.GetValue(createResult.Value)!);

        var editRequest = BalancedRequest(seed, amount: 400m);
        editRequest.Description = "updated description";

        var updateResult = await controller.Update(createdId, editRequest);
        Assert.IsType<OkObjectResult>(updateResult);

        var vouchers = await context.VoucherHeaders.Include(v => v.Lines).ToListAsync();
        Assert.Single(vouchers); // no duplicate voucher was created
        var updated = vouchers.Single();
        Assert.Equal(createdId, updated.Id);
        Assert.Equal(400m, updated.TotalDebits);
        Assert.Equal(400m, updated.TotalCredits);
        Assert.Equal("updated description", updated.Description);
        Assert.Equal("tester", updated.LastModifiedBy);
        Assert.Equal(2, updated.Lines.Count);
    }

    [Fact]
    public async Task Update_InvalidVoucherId_ReturnsNotFound()
    {
        using var context = CreateContext(nameof(Update_InvalidVoucherId_ReturnsNotFound));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var result = await controller.Update(999999, BalancedRequest(seed));

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Update_UnbalancedVoucher_IsRejected()
    {
        using var context = CreateContext(nameof(Update_UnbalancedVoucher_IsRejected));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var createResult = Assert.IsType<OkObjectResult>(await controller.Save(BalancedRequest(seed)));
        var createdId = (int)(createResult.Value!.GetType().GetProperty("id")!.GetValue(createResult.Value)!);

        var unbalanced = BalancedRequest(seed, amount: 100m);
        unbalanced.Lines[1].CreditAmount = 90m;

        var result = await controller.Update(createdId, unbalanced);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_InvalidAccountIds_AreRejected()
    {
        using var context = CreateContext(nameof(Save_InvalidAccountIds_AreRejected));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var request = BalancedRequest(seed);
        request.Lines[0].SubsidiaryAccountId = 987654;

        var result = await controller.Save(request);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_LineWithBothDebitAndCredit_IsRejected()
    {
        using var context = CreateContext(nameof(Save_LineWithBothDebitAndCredit_IsRejected));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var request = BalancedRequest(seed);
        request.Lines[0].CreditAmount = 250m; // now both debit and credit on the same line

        var result = await controller.Save(request);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_IncompleteLines_AreRejected()
    {
        using var context = CreateContext(nameof(Save_IncompleteLines_AreRejected));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var request = BalancedRequest(seed);
        request.Lines[0].SubsidiaryAccountId = 0; // missing account

        var result = await controller.Save(request);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_TooFewLines_IsRejected()
    {
        using var context = CreateContext(nameof(Save_TooFewLines_IsRejected));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var request = BalancedRequest(seed);
        request.Lines.RemoveAt(1);

        var result = await controller.Save(request);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_InvalidJalaliDate_IsRejected_NotSilentlyReplacedWithToday()
    {
        using var context = CreateContext(nameof(Save_InvalidJalaliDate_IsRejected_NotSilentlyReplacedWithToday));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var request = BalancedRequest(seed, date: "1404/13/40");

        var result = await controller.Save(request);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_PersianDigitsInDate_AreAccepted()
    {
        using var context = CreateContext(nameof(Save_PersianDigitsInDate_AreAccepted));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var request = BalancedRequest(seed, date: "۱۴۰۴/۰۳/۱۵");

        var result = await controller.Save(request);
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task Update_PermanentVoucher_IsRejected()
    {
        using var context = CreateContext(nameof(Update_PermanentVoucher_IsRejected));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        var createResult = Assert.IsType<OkObjectResult>(await controller.Save(BalancedRequest(seed)));
        var createdId = (int)(createResult.Value!.GetType().GetProperty("id")!.GetValue(createResult.Value)!);

        var voucher = await context.VoucherHeaders.SingleAsync(v => v.Id == createdId);
        voucher.Status = VoucherStatus.Permanent;
        await context.SaveChangesAsync();

        var result = await controller.Update(createdId, BalancedRequest(seed, amount: 999m));
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Save_LargeAmounts_PreserveIntegerPrecision()
    {
        using var context = CreateContext(nameof(Save_LargeAmounts_PreserveIntegerPrecision));
        var seed = await SeedAsync(context);
        var controller = CreateController(context);

        const decimal largeAmount = 9_999_999_999_999m;
        var request = BalancedRequest(seed, amount: largeAmount);

        var createResult = Assert.IsType<OkObjectResult>(await controller.Save(request));
        var createdId = (int)(createResult.Value!.GetType().GetProperty("id")!.GetValue(createResult.Value)!);

        var persisted = await context.VoucherHeaders.SingleAsync(v => v.Id == createdId);
        Assert.Equal(largeAmount, persisted.TotalDebits);
        Assert.Equal(largeAmount, persisted.TotalCredits);
    }

    [Fact]
    public async Task Update_RejectsMovingVoucherToAnotherFiscalYear()
    {
        using var context = CreateContext(nameof(Update_RejectsMovingVoucherToAnotherFiscalYear));
        var seed = await SeedAsync(context, year: 2025);

        // Second open fiscal year (Gregorian 2026 == Jalali 1405).
        var otherYear = new FiscalYear
        {
            YearName = "2026",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        };
        context.FiscalYears.Add(otherYear);
        await context.SaveChangesAsync();

        var controller = CreateController(context);
        var createResult = Assert.IsType<OkObjectResult>(await controller.Save(BalancedRequest(seed, date: "1404/05/10")));
        var createdId = (int)(createResult.Value!.GetType().GetProperty("id")!.GetValue(createResult.Value)!);

        var moved = BalancedRequest(seed, date: "1405/05/10");
        var result = await controller.Update(createdId, moved);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    private sealed record ContractSeed(int FiscalYearId, int JournalTypeId, int CashAccountId, int PayableAccountId);
}
