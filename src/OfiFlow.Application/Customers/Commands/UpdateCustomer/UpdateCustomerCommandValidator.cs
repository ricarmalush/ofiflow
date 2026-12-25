using FluentValidation;
using OfiFlow.Application.Common.Validation;
using OfiFlow.Domain.Customers;

namespace OfiFlow.Application.Customers.Commands.UpdateCustomer;

public sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Customer.NameMaxLength);

        RuleFor(x => x.Email)
            .ValidEmail()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Phone)
            .ValidPhone()
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.Address).MaximumLength(Customer.AddressMaxLength);
        RuleFor(x => x.Notes).MaximumLength(Customer.NotesMaxLength);

        // Datos fiscales (spec 027): las mismas reglas que el alta.
        RuleFor(x => x.LegalName).MaximumLength(Customer.LegalNameMaxLength);

        RuleFor(x => x.TaxId)
            .ValidTaxId()
            .When(x => !string.IsNullOrWhiteSpace(x.TaxId));

        RuleFor(x => x.FiscalAddressLine).MaximumLength(Customer.FiscalAddressLineMaxLength);

        RuleFor(x => x.FiscalPostalCode)
            .ValidFiscalPostalCode()
            .When(x => !string.IsNullOrWhiteSpace(x.FiscalPostalCode));

        RuleFor(x => x.FiscalCity).MaximumLength(Customer.FiscalCityMaxLength);
        RuleFor(x => x.FiscalProvince).MaximumLength(Customer.FiscalProvinceMaxLength);

        RuleFor(x => x)
            .Must(x => ValidationRules.FiscalAddressIsComplete(x.FiscalAddressLine, x.FiscalPostalCode, x.FiscalCity))
            .WithErrorCode(CustomerErrors.FiscalAddressIncomplete);
    }
}
