using System.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Platform.Infrastructure.Persistence;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;

/// <summary>
/// پیاده‌سازی کلاینت فقط‌خواندنی SQL Server راهکاران با تفکیک رشته اتصال و رمزنگاری
/// </summary>
public class RahkaranSqlClient : IRahkaranClient
{
    private readonly IOptionsMonitor<RahkaranOptions> _options;
    private readonly PlatformDbContext _platformContext;
    private readonly IDataProtector _passwordProtector;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RahkaranSqlClient> _logger;

    public RahkaranSqlClient(
        IOptionsMonitor<RahkaranOptions> options,
        PlatformDbContext platformContext,
        IDataProtectionProvider dataProtectionProvider,
        IConfiguration configuration,
        ILogger<RahkaranSqlClient> logger)
    {
        _options = options;
        _platformContext = platformContext;
        _passwordProtector = dataProtectionProvider.CreateProtector("ManagementDashboard.DatabasePasswords.v1");
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<List<RahkaranStatementRowDto>> FetchStatementsAsync(
        string? dlCode,
        string? contractCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dlCode) && string.IsNullOrWhiteSpace(contractCode))
        {
            return [];
        }

        var connectionString = await ResolveConnectionStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("رشته اتصال به پایگاه داده راهکاران در تنظیمات سامانه یا اتصالات پایگاه داده پیکربندی نشده است.");
        }

        var query = _options.CurrentValue.QueryTemplate;
        if (string.IsNullOrWhiteSpace(query))
        {
            query = new RahkaranOptions().QueryTemplate;
        }

        var results = new List<RahkaranStatementRowDto>();

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(query, connection)
        {
            CommandTimeout = 30,
            CommandType = CommandType.Text
        };

        command.Parameters.Add(new SqlParameter("@DLCode", SqlDbType.NVarChar, 50)
        {
            Value = string.IsNullOrWhiteSpace(dlCode) ? DBNull.Value : dlCode.Trim()
        });

        command.Parameters.Add(new SqlParameter("@ContractCode", SqlDbType.NVarChar, 50)
        {
            Value = string.IsNullOrWhiteSpace(contractCode) ? DBNull.Value : contractCode.Trim()
        });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new RahkaranStatementRowDto
            {
                ExternalStatementId = GetStringSafe(reader, "ExternalStatementId", Guid.NewGuid().ToString("N")),
                StatementNumber = GetStringSafe(reader, "StatementNumber", "1"),
                StatementType = GetStringSafe(reader, "StatementType", "موقت"),
                StatementDate = GetDateTimeSafe(reader, "StatementDate", DateTime.UtcNow),
                GrossCumulativeAmount = GetDecimalSafe(reader, "GrossCumulativeAmount"),
                CurrentPeriodGrossAmount = GetDecimalSafe(reader, "CurrentPeriodGrossAmount"),
                ApprovedAmount = GetDecimalSafe(reader, "ApprovedAmount"),
                RetentionDeductionAmount = GetDecimalSafe(reader, "RetentionDeductionAmount"),
                EmployerInsuranceWithheldAmount = GetDecimalSafe(reader, "EmployerInsuranceWithheldAmount"),
                AdvanceAmortizationAmount = GetDecimalSafe(reader, "AdvanceAmortizationAmount"),
                TaxOrOtherDeductions = GetDecimalSafe(reader, "TaxOrOtherDeductions"),
                VatAmount = GetDecimalSafe(reader, "VatAmount"),
                NetPayableAmount = GetDecimalSafe(reader, "NetPayableAmount"),
                RahkaranVoucherNumber = GetNullableStringSafe(reader, "RahkaranVoucherNumber"),
                RahkaranVoucherDate = GetNullableDateTimeSafe(reader, "RahkaranVoucherDate")
            };

            results.Add(row);
        }

        return results;
    }

    private async Task<string?> ResolveConnectionStringAsync(CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;

        // ۱. رشته اتصال مستقیم در تنظیمات
        if (!string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return options.ConnectionString;
        }

        // ۲. اتصال با شناسه مشخص در ManagementDatabaseConnections
        if (options.ConnectionId.HasValue && options.ConnectionId.Value > 0)
        {
            var conn = await _platformContext.ManagementDatabaseConnections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == options.ConnectionId.Value, cancellationToken);

            if (conn != null)
            {
                return BuildConnectionString(conn);
            }
        }

        // ۳. جستجوی اتصال ذخیره‌شده با نام راهکاران
        var rahkaranConn = await _platformContext.ManagementDatabaseConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Provider == "SqlServer" && c.Name.Contains("Rahkaran"), cancellationToken);

        if (rahkaranConn != null)
        {
            return BuildConnectionString(rahkaranConn);
        }

        // ۴. بازگشت به رشته اتصال پیش‌فرض یا کانفیگ ConnectionStrings:Rahkaran
        return _configuration.GetConnectionString("Rahkaran")
               ?? _configuration.GetConnectionString("DefaultConnection");
    }

    private string BuildConnectionString(ManagementDatabaseConnection conn)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = conn.Port.HasValue && conn.Port.Value > 0
                ? $"{conn.Host.Trim()},{conn.Port.Value}"
                : conn.Host.Trim(),
            InitialCatalog = string.IsNullOrWhiteSpace(conn.DatabaseName) ? "master" : conn.DatabaseName.Trim(),
            TrustServerCertificate = conn.TrustServerCertificate,
            ConnectTimeout = 15
        };

        if (string.IsNullOrWhiteSpace(conn.Username))
        {
            builder.IntegratedSecurity = true;
        }
        else
        {
            builder.UserID = conn.Username.Trim();
            if (!string.IsNullOrWhiteSpace(conn.ProtectedPassword))
            {
                builder.Password = _passwordProtector.Unprotect(conn.ProtectedPassword);
            }
        }

        return builder.ConnectionString;
    }

    private static string GetStringSafe(SqlDataReader reader, string column, string defaultValue)
    {
        try
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? defaultValue : reader.GetValue(ordinal).ToString() ?? defaultValue;
        }
        catch
        {
            return defaultValue;
        }
    }

    private static string? GetNullableStringSafe(SqlDataReader reader, string column)
    {
        try
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal).ToString();
        }
        catch
        {
            return null;
        }
    }

    private static decimal GetDecimalSafe(SqlDataReader reader, string column)
    {
        try
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? 0m : Convert.ToDecimal(reader.GetValue(ordinal));
        }
        catch
        {
            return 0m;
        }
    }

    private static DateTime GetDateTimeSafe(SqlDataReader reader, string column, DateTime defaultValue)
    {
        try
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? defaultValue : Convert.ToDateTime(reader.GetValue(ordinal));
        }
        catch
        {
            return defaultValue;
        }
    }

    private static DateTime? GetNullableDateTimeSafe(SqlDataReader reader, string column)
    {
        try
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : Convert.ToDateTime(reader.GetValue(ordinal));
        }
        catch
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<(bool Success, string Message, int SampleCount)> TestConnectionAsync(
        string? connectionStringOverride,
        string? queryTemplateOverride,
        CancellationToken cancellationToken = default)
    {
        var connStr = !string.IsNullOrWhiteSpace(connectionStringOverride)
            ? connectionStringOverride
            : await ResolveConnectionStringAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(connStr))
        {
            return (false, "رشته اتصال به پایگاه داده راهکاران مشخص نشده است.", 0);
        }

        try
        {
            using var connection = new SqlConnection(connStr);
            await connection.OpenAsync(cancellationToken);

            var query = !string.IsNullOrWhiteSpace(queryTemplateOverride)
                ? queryTemplateOverride
                : (_options.CurrentValue.QueryTemplate ?? new RahkaranOptions().QueryTemplate);

            using var cmd = new SqlCommand(query, connection);
            cmd.CommandTimeout = 10;
            cmd.Parameters.AddWithValue("@DLCode", DBNull.Value);
            cmd.Parameters.AddWithValue("@ContractCode", DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            int count = 0;
            while (await reader.ReadAsync(cancellationToken) && count < 5)
            {
                count++;
            }

            return (true, $"اتصال به پایگاه داده راهکاران با موفقیت برقرار شد. ({count} ردیف نمونه واکشی شد)", count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to test Rahkaran database connection.");
            return (false, $"خطا در اتصال به پایگاه داده راهکاران: {ex.Message}", 0);
        }
    }
}
