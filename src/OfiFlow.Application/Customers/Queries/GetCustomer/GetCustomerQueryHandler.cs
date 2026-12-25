using MediatR;
using Microsoft.EntityFrameworkCore;
using OfiFlow.Application.Common.Abstractions;
using OfiFlow.Application.Common.Persistence;
using OfiFlow.Domain.Tenancy;

namespace OfiFlow.Application.Customers.Queries.GetCustomer;

public sealed class GetCustomerQueryHandler(IApplicationDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerQuery, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(GetCustomerQuery request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (customer is null)
        {
            return null;
        }

        // Spec 027 R8: el bloque fiscal solo para quien tiene Customers.ReadFiscal, decidido aquí y no en el endpoint. Sin él, el cliente
        // se devuelve igual pero sin el bloque: no es un error. El rol efectivo lo verificó ya el AuthorizationBehavior.
        var canReadFiscal = currentUser.Role is { } role && RolePermissions.Has(role, Permission.CustomersReadFiscal);

        var fiscal = canReadFiscal
            ? new CustomerFiscalDto(
                customer.LegalName,
                customer.TaxId?.Value,
                customer.FiscalAddressLine,
                customer.FiscalPostalCode?.Value,
                customer.FiscalCity,
                customer.FiscalProvince)
            : null;

        return new CustomerDto(
            customer.Id,
            customer.Type.ToString(),
            customer.Name,
            customer.Email?.Value,
            customer.Phone?.Value,
            customer.Address,
            customer.Notes,
            fiscal);
    }
}
