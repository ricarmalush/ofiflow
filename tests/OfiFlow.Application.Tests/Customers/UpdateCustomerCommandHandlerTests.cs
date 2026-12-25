using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OfiFlow.Application.Common.Exceptions;
using OfiFlow.Application.Common.Logging;
using OfiFlow.Application.Customers.Commands.UpdateCustomer;
using OfiFlow.Application.Tests.Common;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;
using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Application.Tests.Customers;

public class UpdateCustomerCommandHandlerTests
{
    private const string ValidDni = "12345678Z";
    private const string ValidPostalCode = "28001";

    [Fact]
    public async Task Handle_UpdatesExistingCustomer()
    {
        await using var db = TestDbContextFactory.Create();
        var customer = Customer.Create(Guid.NewGuid(), CustomerType.Person, "Juan", null, null, null, null);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        var handler = NewHandler(db, new ListLogger<UpdateCustomerCommandHandler>());
        await handler.Handle(
            new UpdateCustomerCommand(customer.Id, "Juan Actualizado", "juan@test.com", null, "Calle Mayor 1", null),
            CancellationToken.None);

        var updated = await db.Customers.FirstAsync(c => c.Id == customer.Id);
        Assert.Equal("Juan Actualizado", updated.Name);
        Assert.Equal("juan@test.com", updated.Email?.Value);
        Assert.Equal("Calle Mayor 1", updated.Address);
    }

    [Fact]
    public async Task Handle_WithUnknownId_ThrowsNotFound()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = NewHandler(db, new ListLogger<UpdateCustomerCommandHandler>());

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new UpdateCustomerCommand(Guid.NewGuid(), "Juan", null, null, null, null), CancellationToken.None));

        Assert.Equal(CustomerErrors.NotFound, exception.Code);
    }

    // --- Spec 027 R12: el evento 1412 solo cuando el bloque fiscal cambia, sin ningún valor ---

    [Fact]
    public async Task Handle_FillingTheFiscalBlock_LogsOneEvent1412SayingFilled()
    {
        await using var db = TestDbContextFactory.Create();
        var tenantId = Guid.NewGuid();
        var customer = Customer.Create(tenantId, CustomerType.Person, "Juan", null, null, null, null);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        var log = new ListLogger<UpdateCustomerCommandHandler>();
        await NewHandler(db, log, tenantId).Handle(FiscalUpdate(customer.Id, legalName: "José Ruiz"), CancellationToken.None);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(SecurityEventIds.CustomerFiscalInfoChanged, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("rellenado", entry.Message);
        Assert.Contains(customer.Id.ToString(), entry.Message);
    }

    [Fact]
    public async Task Handle_ClearingTheFiscalBlock_LogsOneEvent1412SayingCleared()
    {
        await using var db = TestDbContextFactory.Create();
        var tenantId = Guid.NewGuid();
        var customer = Customer.Create(tenantId, CustomerType.Person, "Juan", null, null, null, null,
            legalName: "José Ruiz", taxId: SpanishTaxId.Create(ValidDni));
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        var log = new ListLogger<UpdateCustomerCommandHandler>();
        await NewHandler(db, log, tenantId).Handle(FiscalUpdate(customer.Id), CancellationToken.None);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(SecurityEventIds.CustomerFiscalInfoChanged, entry.EventId.Id);
        Assert.Contains("borrado", entry.Message);
    }

    [Fact]
    public async Task Handle_ChangingOnlyTheContactInfo_LogsNoEvent()
    {
        await using var db = TestDbContextFactory.Create();
        var tenantId = Guid.NewGuid();
        var customer = Customer.Create(tenantId, CustomerType.Person, "Juan", null, null, null, null,
            legalName: "José Ruiz", taxId: SpanishTaxId.Create(ValidDni));
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        // Mismos datos fiscales (se mandan de nuevo) y solo cambia el nombre de contacto.
        var log = new ListLogger<UpdateCustomerCommandHandler>();
        await NewHandler(db, log, tenantId).Handle(
            new UpdateCustomerCommand(customer.Id, "Juan Actualizado", null, null, null, null, LegalName: "José Ruiz", TaxId: ValidDni),
            CancellationToken.None);

        Assert.Empty(log.Entries);
    }

    [Fact]
    public async Task Handle_SameFiscalValues_LogsNoEvent()
    {
        await using var db = TestDbContextFactory.Create();
        var tenantId = Guid.NewGuid();
        var customer = Customer.Create(tenantId, CustomerType.Person, "Juan", null, null, null, null,
            legalName: "José Ruiz", taxId: SpanishTaxId.Create(ValidDni));
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        var log = new ListLogger<UpdateCustomerCommandHandler>();
        await NewHandler(db, log, tenantId).Handle(FiscalUpdate(customer.Id, legalName: "José Ruiz", taxId: ValidDni), CancellationToken.None);

        Assert.Empty(log.Entries);
    }

    [Fact]
    public async Task Handle_TheEventNeverContainsAFiscalValue()
    {
        await using var db = TestDbContextFactory.Create();
        var tenantId = Guid.NewGuid();
        var customer = Customer.Create(tenantId, CustomerType.Person, "Juan", null, null, null, null);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        var log = new ListLogger<UpdateCustomerCommandHandler>();
        await NewHandler(db, log, tenantId).Handle(
            FiscalUpdate(customer.Id, legalName: "Razón Secreta SL", taxId: ValidDni, line: "Calle Secreta 9", postal: ValidPostalCode, city: "Madrid", province: "Madrid"),
            CancellationToken.None);

        var entry = Assert.Single(log.Entries);
        Assert.DoesNotContain(ValidDni, entry.Message);
        Assert.DoesNotContain("Razón Secreta", entry.Message);
        Assert.DoesNotContain("Calle Secreta", entry.Message);
        Assert.DoesNotContain(ValidPostalCode, entry.Message);
    }

    private static UpdateCustomerCommandHandler NewHandler(
        OfiFlow.Application.Common.Persistence.IApplicationDbContext db,
        ILogger<UpdateCustomerCommandHandler> logger,
        Guid? tenantId = null) =>
        new(db, new FakeCurrentUser(TenantRole.Owner, userId: Guid.NewGuid(), tenantId: tenantId ?? Guid.NewGuid()), logger);

    private static UpdateCustomerCommand FiscalUpdate(
        Guid id,
        string? legalName = null,
        string? taxId = null,
        string? line = null,
        string? postal = null,
        string? city = null,
        string? province = null) =>
        new(id, "Juan", null, null, null, null, legalName, taxId, line, postal, city, province);
}
