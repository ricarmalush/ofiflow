using OfiFlow.Domain.Common;
using OfiFlow.Domain.Company;

namespace OfiFlow.Domain.Customers;

public sealed class Customer : AggregateRoot, ITenantOwned, IAuditable
{
    // Longitudes máximas: fuente única para EF Core y los Validators (ADR-009 R3).
    public const int NameMaxLength = 200;
    public const int AddressMaxLength = 500;
    public const int NotesMaxLength = 2000;

    // Datos fiscales del destinatario (spec 027). Todos opcionales (R1).
    public const int LegalNameMaxLength = 200;
    public const int FiscalAddressLineMaxLength = 200;
    public const int FiscalCityMaxLength = 100;
    public const int FiscalProvinceMaxLength = 100;

    public Guid TenantId { get; private set; }

    public CustomerType Type { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public Email? Email { get; private set; }

    public PhoneNumber? Phone { get; private set; }

    public string? Address { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Nombre fiscal, si difiere de <see cref="Name"/> (R5). Si no se da, la factura usa <see cref="Name"/>.</summary>
    public string? LegalName { get; private set; }

    public SpanishTaxId? TaxId { get; private set; }

    public string? FiscalAddressLine { get; private set; }

    public SpanishPostalCode? FiscalPostalCode { get; private set; }

    public string? FiscalCity { get; private set; }

    public string? FiscalProvince { get; private set; }

    /// <summary>Hay algún dato fiscal guardado (aunque sea uno solo). Sirve para saber si un cambio rellena o borra el bloque.</summary>
    public bool HasFiscalInfo =>
        LegalName is not null || TaxId is not null || FiscalAddressLine is not null
        || FiscalPostalCode is not null || FiscalCity is not null || FiscalProvince is not null;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    private Customer()
    {
        // Requerido por EF Core.
    }

    private Customer(
        Guid id,
        Guid tenantId,
        CustomerType type,
        string name,
        Email? email,
        PhoneNumber? phone,
        string? address,
        string? notes)
        : base(id)
    {
        TenantId = tenantId;
        Type = type;
        Name = name;
        Email = email;
        Phone = phone;
        Address = address;
        Notes = notes;
    }

    public static Customer Create(
        Guid tenantId,
        CustomerType type,
        string name,
        Email? email,
        PhoneNumber? phone,
        string? address,
        string? notes,
        string? legalName = null,
        SpanishTaxId? taxId = null,
        string? fiscalAddressLine = null,
        SpanishPostalCode? fiscalPostalCode = null,
        string? fiscalCity = null,
        string? fiscalProvince = null)
    {
        ValidateName(name);

        var customer = new Customer(Guid.NewGuid(), tenantId, type, name.Trim(), email, phone, address, notes);
        customer.UpdateFiscalInfo(legalName, taxId, fiscalAddressLine, fiscalPostalCode, fiscalCity, fiscalProvince);

        return customer;
    }

    /// <summary>
    /// Sustituye el bloque fiscal entero (spec 027 R6): un opcional ausente borra el anterior. Las reglas
    /// viven aquí: el domicilio es todo o nada (R4) y los textos van recortados, con un vacío convertido en <c>null</c> (R7).
    /// Los objetos de valor llegan ya construidos, así que el NIF y el código postal ya son válidos.
    /// Devuelve <c>true</c> si cambió algún valor; sin cambio no hay evento de auditoría (spec 027 R12).
    /// </summary>
    public bool UpdateFiscalInfo(
        string? legalName,
        SpanishTaxId? taxId,
        string? fiscalAddressLine,
        SpanishPostalCode? fiscalPostalCode,
        string? fiscalCity,
        string? fiscalProvince)
    {
        var line = Optional(fiscalAddressLine, FiscalAddressLineMaxLength, nameof(fiscalAddressLine));
        var city = Optional(fiscalCity, FiscalCityMaxLength, nameof(fiscalCity));
        var address = line is not null || city is not null || fiscalPostalCode is not null;

        if (address && (line is null || city is null || fiscalPostalCode is null))
        {
            throw new DomainException(CustomerErrors.FiscalAddressIncomplete);
        }

        var legal = Optional(legalName, LegalNameMaxLength, nameof(legalName));
        var province = Optional(fiscalProvince, FiscalProvinceMaxLength, nameof(fiscalProvince));

        var changed = LegalName != legal
            || !Equals(TaxId, taxId)
            || FiscalAddressLine != line
            || !Equals(FiscalPostalCode, fiscalPostalCode)
            || FiscalCity != city
            || FiscalProvince != province;

        LegalName = legal;
        TaxId = taxId;
        FiscalAddressLine = line;
        FiscalPostalCode = fiscalPostalCode;
        FiscalCity = city;
        FiscalProvince = province;

        return changed;
    }

    private static string? Optional(string? value, int maxLength, string name)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, maxLength, name);

        return trimmed;
    }

    public void UpdateContactInfo(string name, Email? email, PhoneNumber? phone, string? address, string? notes)
    {
        ValidateName(name);

        Name = name.Trim();
        Email = email;
        Phone = phone;
        Address = address;
        Notes = notes;
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException(CustomerErrors.NameRequired);
        }
    }
}
