using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OfiFlow.Application.Customers;
using OfiFlow.Application.Customers.Commands.CreateCustomer;
using OfiFlow.Application.Customers.Commands.UpdateCustomer;
using OfiFlow.Application.Customers.Queries.GetCustomer;
using OfiFlow.Application.Tests.Common;
using OfiFlow.Domain.Customers;
using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Application.Tests.Customers;

/// <summary>Spec 027 R2 a R8 en Application: validación, normalización y omisión del bloque fiscal según el permiso.</summary>
public class CustomerFiscalInfoApplicationTests
{
    // 12345678Z es un DNI con control correcto.
    private const string ValidDni = "12345678Z";
    private const string ValidPostalCode = "28001";

    private static CreateCustomerCommand CreateWith(
        string? taxId = null,
        string? postalCode = null,
        string? line = null,
        string? city = null,
        string? legalName = null) =>
        new(CustomerType.Person, "Juan Pérez", null, null, null, null,
            LegalName: legalName, TaxId: taxId, FiscalAddressLine: line,
            FiscalPostalCode: postalCode, FiscalCity: city, FiscalProvince: null);

    private static IReadOnlyCollection<string?> ErrorCodes(FluentValidation.Results.ValidationResult result) =>
        result.Errors.Select(e => e.ErrorCode).ToList();

    // --- Validación (400 antes de llegar al dominio) ---

    [Fact]
    public void Validator_WithoutAnyFiscalData_IsValid()
    {
        // R1: nada es obligatorio.
        var result = new CreateCustomerCommandValidator().Validate(CreateWith());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validator_WithAWrongTaxIdControl_ReturnsTheCustomerCode()
    {
        var result = new CreateCustomerCommandValidator().Validate(CreateWith(taxId: "12345678A"));

        Assert.Contains(CustomerErrors.TaxIdInvalid, ErrorCodes(result));
    }

    [Fact]
    public void Validator_WithAnUnknownPostalProvince_ReturnsTheCustomerCode()
    {
        var result = new CreateCustomerCommandValidator().Validate(CreateWith(postalCode: "53001"));

        Assert.Contains(CustomerErrors.PostalCodeInvalid, ErrorCodes(result));
    }

    [Fact]
    public void Validator_WithAPartialAddress_ReturnsTheIncompleteCode()
    {
        // R4: calle sí, ciudad no.
        var result = new CreateCustomerCommandValidator().Validate(CreateWith(line: "Calle Mayor 1", postalCode: ValidPostalCode));

        Assert.Contains(CustomerErrors.FiscalAddressIncomplete, ErrorCodes(result));
    }

    [Fact]
    public void Validator_WithACompleteAddress_IsValid()
    {
        var result = new CreateCustomerCommandValidator().Validate(
            CreateWith(line: "Calle Mayor 1", postalCode: ValidPostalCode, city: "Madrid"));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validator_WithALegalNameOverTheLimit_IsRejected()
    {
        var tooLong = new string('a', Customer.LegalNameMaxLength + 1);

        var result = new CreateCustomerCommandValidator().Validate(CreateWith(legalName: tooLong));

        Assert.False(result.IsValid);
    }

    // --- Alta: se guarda normalizado ---

    [Fact]
    public async Task Create_WithALowercaseTaxId_StoresItNormalized()
    {
        await using var db = TestDbContextFactory.Create();
        var handler = new CreateCustomerCommandHandler(db, new FakeTenantContext(Guid.NewGuid()));

        var id = await handler.Handle(CreateWith(taxId: " 12345678z "), CancellationToken.None);

        var customer = await db.Customers.FirstAsync(c => c.Id == id);
        Assert.Equal(ValidDni, customer.TaxId?.Value);
    }

    // --- Modificación: el bloque se sustituye entero ---

    [Fact]
    public async Task Update_WithoutFiscalFields_ClearsThePreviousBlock()
    {
        await using var db = TestDbContextFactory.Create();
        var tenantId = Guid.NewGuid();
        var created = Customer.Create(tenantId, CustomerType.Person, "Juan Pérez", null, null, null, null,
            legalName: "José Ruiz", taxId: OfiFlow.Domain.Company.SpanishTaxId.Create(ValidDni));
        db.Customers.Add(created);
        await db.SaveChangesAsync(CancellationToken.None);

        var handler = new UpdateCustomerCommandHandler(db, new FakeCurrentUser(TenantRole.Owner, tenantId: tenantId), NullLogger<UpdateCustomerCommandHandler>.Instance);
        await handler.Handle(new UpdateCustomerCommand(created.Id, "Juan Pérez", null, null, null, null), CancellationToken.None);

        var customer = await db.Customers.FirstAsync(c => c.Id == created.Id);
        Assert.Null(customer.LegalName);
        Assert.Null(customer.TaxId);
    }

    // --- Lectura: el bloque solo para quien tiene Customers.ReadFiscal (R8) ---

    private static async Task<CustomerDto?> ReadAs(TenantRole role)
    {
        await using var db = TestDbContextFactory.Create();
        var customer = Customer.Create(Guid.NewGuid(), CustomerType.Person, "Juan Pérez", null, null, null, null,
            legalName: "José Ruiz", taxId: OfiFlow.Domain.Company.SpanishTaxId.Create(ValidDni));
        db.Customers.Add(customer);
        await db.SaveChangesAsync(CancellationToken.None);

        var handler = new GetCustomerQueryHandler(db, new FakeCurrentUser(role));
        return await handler.Handle(new GetCustomerQuery(customer.Id), CancellationToken.None);
    }

    [Theory]
    [InlineData(TenantRole.Owner)]
    [InlineData(TenantRole.Admin)]
    [InlineData(TenantRole.Manager)]
    [InlineData(TenantRole.Employee)]
    public async Task Get_ForARoleWithReadFiscal_ReturnsTheFiscalBlock(TenantRole role)
    {
        var result = await ReadAs(role);

        Assert.NotNull(result?.Fiscal);
        Assert.Equal("José Ruiz", result!.Fiscal!.LegalName);
        Assert.Equal(ValidDni, result.Fiscal.TaxId);
    }

    [Fact]
    public async Task Get_ForATechnician_ReturnsTheCustomerWithoutTheFiscalBlock()
    {
        // Sigue viendo al cliente (no es un error); lo que no ve es el bloque fiscal, ni con valores ni con nulls que delaten que existe.
        var result = await ReadAs(TenantRole.Technician);

        Assert.NotNull(result);
        Assert.Equal("Juan Pérez", result!.Name);
        Assert.Null(result.Fiscal);
    }
}
