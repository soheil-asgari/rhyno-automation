using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Infrastructure.BackgroundWorkers;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;
using OfficeAutomation.Modules.Contracting.Infrastructure.Sms;
using OfficeAutomation.Modules.Office.Infrastructure.Persistence;
using OfficeAutomation.Modules.Platform.Infrastructure.Persistence;
using OfficeAutomation.Services;
using Xunit;

namespace OfficeAutomation.Tests;

public class ContractingDependencyInjectionTests
{
    private class TestHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new HttpClient();
    }

    [Fact]
    public void ContractingServices_DIContainerValidation_BuildsAndResolvesWithNoCircularDependencies()
    {
        // Arrange: configure ServiceCollection with strict ValidateOnBuild and ValidateScopes
        var services = new ServiceCollection();

        // 1. Core / Logging / Options / DataProtection / Configuration
        services.AddLogging(b => b.AddProvider(NullLoggerProvider.Instance));
        services.AddDataProtection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IHttpClientFactory, TestHttpClientFactory>();

        // 2. DbContexts (Scoped)
        services.AddDbContext<ContractingDbContext>(options =>
            options.UseInMemoryDatabase("DI_Test_ContractingDb_" + Guid.NewGuid()));
        services.AddDbContext<OfficeDbContext>(options =>
            options.UseInMemoryDatabase("DI_Test_OfficeDb_" + Guid.NewGuid()));
        services.AddDbContext<PlatformDbContext>(options =>
            options.UseInMemoryDatabase("DI_Test_PlatformDb_" + Guid.NewGuid()));

        // 3. Dependent platform / office services
        services.AddScoped<NotificationService>();

        // 4. Contracting module registrations (exact mirror of Program.cs)
        services.Configure<ContractingSmsOptions>(opt => { opt.Provider = "Mock"; opt.Enabled = true; });
        services.Configure<RahkaranOptions>(opt => { opt.RoundingTolerance = 1000m; });

        services.AddScoped<IContractingCalculationService, ContractingCalculationService>();
        services.AddScoped<IContractingSmsSender, ConfigurableSmsSender>();
        services.AddScoped<IContractingAlertMessageBuilder, ContractingAlertMessageBuilder>();

        // Acyclic Contracting Insurance & Alert DI registrations:
        services.AddScoped<IContractInsuranceCreditQueryService, ContractInsuranceCreditQueryService>();
        services.AddScoped<IContractingAlertEvaluatorService, ContractingAlertEvaluatorService>();
        services.AddScoped<IContractInsuranceCreditService, ContractInsuranceCreditService>();

        services.AddScoped<IRahkaranClient, RahkaranSqlClient>();
        services.AddScoped<IRahkaranProgressStatementSyncService, RahkaranProgressStatementSyncService>();
        services.AddScoped<IContractingService, ContractingService>();
        services.AddScoped<IContractingExcelExportService, ContractingExcelExportService>();

        // 5. Background Hosted Service (Singleton)
        services.AddHostedService<ContractingAlertMonitorHostedService>();

        // Act: Build ServiceProvider with ValidateOnBuild=true & ValidateScopes=true
        // This will throw immediately if any circular dependency, captive dependency, or missing service exists!
        var serviceProviderOptions = new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        };

        var provider = services.BuildServiceProvider(serviceProviderOptions);

        // Assert: resolve all scoped services inside a scope
        using (var scope = provider.CreateScope())
        {
            var queryService = scope.ServiceProvider.GetRequiredService<IContractInsuranceCreditQueryService>();
            Assert.NotNull(queryService);

            var evaluatorService = scope.ServiceProvider.GetRequiredService<IContractingAlertEvaluatorService>();
            Assert.NotNull(evaluatorService);

            var creditService = scope.ServiceProvider.GetRequiredService<IContractInsuranceCreditService>();
            Assert.NotNull(creditService);

            var contractingService = scope.ServiceProvider.GetRequiredService<IContractingService>();
            Assert.NotNull(contractingService);

            var excelExportService = scope.ServiceProvider.GetRequiredService<IContractingExcelExportService>();
            Assert.NotNull(excelExportService);
        }

        // Assert: resolve hosted service from root provider (Singleton) without scope violations
        var hostedServices = provider.GetServices<IHostedService>();
        Assert.Contains(hostedServices, s => s is ContractingAlertMonitorHostedService);
    }
}
