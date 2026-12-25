using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfiFlow.Domain.Common;
using OfiFlow.Domain.Company;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Type)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(Customer.NameMaxLength);

        builder.Property(c => c.Email)
            .HasConversion(
                email => email == null ? null : email.Value,
                value => value == null ? null : Email.Create(value))
            .HasMaxLength(Email.MaxLength);

        builder.Property(c => c.Phone)
            .HasConversion(
                phone => phone == null ? null : phone.Value,
                value => value == null ? null : PhoneNumber.Create(value))
            .HasMaxLength(PhoneNumber.MaxLength);

        builder.Property(c => c.Address).HasMaxLength(Customer.AddressMaxLength);
        builder.Property(c => c.Notes).HasMaxLength(Customer.NotesMaxLength);

        // Datos fiscales (spec 027): todos opcionales. Longitudes desde las constantes del dominio (la misma fuente que los validadores).
        builder.Property(c => c.LegalName).HasMaxLength(Customer.LegalNameMaxLength);

        // El NIF se guarda normalizado. `Create` ya lo validó, así que leer una fila nunca falla por su forma.
        builder.Property(c => c.TaxId)
            .HasConversion(
                taxId => taxId == null ? null : taxId.Value,
                value => value == null ? null : SpanishTaxId.Create(value))
            .HasMaxLength(SpanishTaxId.MaxLength);

        builder.Property(c => c.FiscalAddressLine).HasMaxLength(Customer.FiscalAddressLineMaxLength);

        builder.Property(c => c.FiscalPostalCode)
            .HasConversion(
                code => code == null ? null : code.Value,
                value => value == null ? null : SpanishPostalCode.Create(value))
            .HasMaxLength(SpanishPostalCode.Length);

        builder.Property(c => c.FiscalCity).HasMaxLength(Customer.FiscalCityMaxLength);
        builder.Property(c => c.FiscalProvince).HasMaxLength(Customer.FiscalProvinceMaxLength);
    }
}
