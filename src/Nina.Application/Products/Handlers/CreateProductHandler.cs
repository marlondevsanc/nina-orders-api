using Nina.Domain.Products;
using Nina.Application.Products.Commands;
using Mediator;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Products.Dtos;
using Nina.Application.Common.Exceptions;

namespace Nina.Application.Products.Handlers;

/// <summary>Alta de producto. Exige rol <c>Admin</c> (§12.2 de FASE 1; §11.1: Operator solo consulta productos).</summary>
public sealed class CreateProductHandler(
    IProductRepository products,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProductCommand, ProductDto>
{
    public async ValueTask<ProductDto> Handle(CreateProductCommand command, CancellationToken cancellationToken)
    {
        currentUser.EnsureAdmin();

        var product = Product.Create(command.Name, command.UnitPrice, command.Description);

        await products.AddAsync(product, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDto.From(product);
    }
}
