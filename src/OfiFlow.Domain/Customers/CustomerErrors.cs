namespace OfiFlow.Domain.Customers;

/// <summary>
/// Códigos de error del contexto Customers (ADR-011). Son contrato público: no se cambian ni se
/// reutilizan con otro significado. El texto de cada uno está en Api/Resources/ErrorMessages.resx.
/// </summary>
public static class CustomerErrors
{
    public const string NameRequired = "customer.name_required";
    public const string PhoneRequired = "customer.phone_required";
    public const string PhoneInvalid = "customer.phone_invalid";

    /// <summary>NIF o CIF con el carácter de control que no cuadra (spec 027 R2). Lo comprueba la validación antes que el dominio.</summary>
    public const string TaxIdInvalid = "customer.tax_id_invalid";

    /// <summary>Código postal que no es de cinco cifras o cuya provincia no existe (spec 027 R3).</summary>
    public const string PostalCodeInvalid = "customer.postal_code_invalid";

    /// <summary>Domicilio fiscal a medias: si se da uno de sus tres campos, hay que dar los tres (spec 027 R4).</summary>
    public const string FiscalAddressIncomplete = "customer.fiscal_address_incomplete";

    public const string NotFound = "customer.not_found";

    /// <summary>No se puede eliminar un cliente con trabajos que no están completados ni cancelados.</summary>
    public const string HasActiveJobs = "customer.has_active_jobs";

    /// <summary>No se puede eliminar un cliente con presupuestos: es un documento comercial y no se borra a espaldas de nadie (spec 023 R13).</summary>
    public const string HasQuotes = "customer.has_quotes";
}
