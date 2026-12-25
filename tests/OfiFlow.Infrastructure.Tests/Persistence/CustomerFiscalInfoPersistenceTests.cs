using Microsoft.EntityFrameworkCore;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;
using OfiFlow.Infrastructure.Tests.Common;

namespace OfiFlow.Infrastructure.Tests.Persistence;

/// <summary>
/// El bloque fiscal del cliente (spec 027, bloque 1) contra SQL Server real: la ida y vuelta de los seis campos, que el NIF se guarda <b>normalizado</b> en la columna,
/// que un cliente sin datos fiscales queda con <c>NULL</c>, que el filtro por empresa aísla los datos fiscales y que la migración deja las seis columnas anulables.
/// </summary>
public class CustomerFiscalInfoPersistenceTests(SqlServerContainerFixture fixture) : IClassFixture<SqlServerContainerFixture>
{
    private readonly SqlServerContainerFixture _fixture = fixture;

    private static readonly string[] FiscalColumns =
    [
        "LegalName", "TaxId", "FiscalAddressLine", "FiscalPostalCode", "FiscalCity", "FiscalProvince"
    ];

    private async Task<Guid> AddFiscalCustomerAsync(Guid tenantId, string taxId = " 12345678z ")
    {
        await using var db = _fixture.CreateDbContext(tenantId);
        var customer = Customer.Create(
            tenantId, CustomerType.Person, "Juan Pérez", null, null, null, null,
            legalName: "José Ruiz Díaz",
            taxId: SpanishTaxId.Create(taxId),
            fiscalAddressLine: "Calle Mayor 1, 2º",
            fiscalPostalCode: SpanishPostalCode.Create("28001"),
            fiscalCity: "Madrid",
            fiscalProvince: "Madrid");

        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer.Id;
    }

    [Fact]
    public async Task EverySixField_SurvivesTheRoundTrip()
    {
        var tenantId = Guid.NewGuid();
        var id = await AddFiscalCustomerAsync(tenantId);

        await using var db = _fixture.CreateDbContext(tenantId);
        var stored = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == id);

        Assert.Equal("José Ruiz Díaz", stored.LegalName);
        Assert.Equal("12345678Z", stored.TaxId?.Value);
        Assert.Equal("Calle Mayor 1, 2º", stored.FiscalAddressLine);
        Assert.Equal("28001", stored.FiscalPostalCode?.Value);
        Assert.Equal("Madrid", stored.FiscalCity);
        Assert.Equal("Madrid", stored.FiscalProvince);
    }

    [Fact]
    public async Task TheTaxIdColumn_HoldsTheNormalizedValue_NotWhatWasTyped()
    {
        var tenantId = Guid.NewGuid();
        var id = await AddFiscalCustomerAsync(tenantId, taxId: " x-1234567-l ");

        await using var db = _fixture.CreateDbContext(tenantId);
        var raw = await db.Database
            .SqlQuery<string>($"SELECT [TaxId] AS [Value] FROM [Customers] WHERE [Id] = {id}")
            .SingleAsync();

        Assert.Equal("X1234567L", raw);
    }

    [Fact]
    public async Task ACustomerWithoutFiscalData_KeepsEverySixColumnNull()
    {
        var tenantId = Guid.NewGuid();
        await using (var db = _fixture.CreateDbContext(tenantId))
        {
            db.Customers.Add(Customer.Create(tenantId, CustomerType.Person, "Cliente sin datos", null, null, null, null));
            await db.SaveChangesAsync();
        }

        await using var read = _fixture.CreateDbContext(tenantId);
        var stored = await read.Customers.AsNoTracking().SingleAsync();

        Assert.Null(stored.LegalName);
        Assert.Null(stored.TaxId);
        Assert.Null(stored.FiscalAddressLine);
        Assert.Null(stored.FiscalPostalCode);
        Assert.Null(stored.FiscalCity);
        Assert.Null(stored.FiscalProvince);
    }

    [Fact]
    public async Task TheFiscalData_OfOneTenant_IsInvisibleToAnother()
    {
        // ADR-002: el filtro por empresa cubre también los datos fiscales, igual que el resto del cliente.
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await AddFiscalCustomerAsync(tenantA);

        await using var asB = _fixture.CreateDbContext(tenantB);
        var visibleToB = await asB.Customers.AsNoTracking().ToListAsync();

        Assert.Empty(visibleToB);
    }

    [Fact]
    public async Task TheSixColumns_AreAllNullable_SoExistingRowsSurviveTheMigration()
    {
        // La migración solo añade columnas: un cliente anterior a ella tiene que seguir siendo válido con las seis a NULL.
        await using var db = _fixture.CreateDbContext(Guid.Empty);
        var nullableCount = await db.Database
            .SqlQueryRaw<int>("""
                SELECT COUNT(*) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_NAME = 'Customers'
                  AND COLUMN_NAME IN ('LegalName', 'TaxId', 'FiscalAddressLine', 'FiscalPostalCode', 'FiscalCity', 'FiscalProvince')
                  AND IS_NULLABLE = 'YES'
                """)
            .SingleAsync();

        Assert.Equal(FiscalColumns.Length, nullableCount);
    }

    [Fact]
    public async Task ThePostalCodeColumn_HoldsExactlyFiveCharacters()
    {
        // Mismo límite que el objeto de valor (spec 024 R4): cinco cifras, sin más.
        await using var db = _fixture.CreateDbContext(Guid.Empty);

        var length = await db.Database
            .SqlQueryRaw<int>("SELECT CHARACTER_MAXIMUM_LENGTH AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Customers' AND COLUMN_NAME = 'FiscalPostalCode'")
            .SingleAsync();

        Assert.Equal(SpanishPostalCode.Length, length);
    }
}
