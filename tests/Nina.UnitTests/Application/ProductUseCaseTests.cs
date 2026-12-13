using Nina.Application.Common.Exceptions;
using Nina.Application.Products.Commands;
using Nina.Application.Products.Handlers;
using Nina.Application.Products.Queries;
using Nina.Domain.Common;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class ProductUseCaseTests
{
    private readonly InMemoryProductRepository _products = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeCurrentUser _currentUser = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));

    [Fact]
    public async Task CreateProduct_persists_active_product_and_saves_once()
    {
        var handler = new CreateProductHandler(_products, _currentUser, _unitOfWork);

        var result = await handler.Handle(new CreateProductCommand("Pollo asado", 150m, "Con pan"), TestContext.Current.CancellationToken);

        result.Name.ShouldBe("Pollo asado");
        result.UnitPrice.ShouldBe(150m);
        result.IsActive.ShouldBeTrue();
        _products.Items.Count.ShouldBe(1);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateProduct_with_negative_price_propagates_the_domain_rule()
    {
        var handler = new CreateProductHandler(_products, _currentUser, _unitOfWork);

        var exception = await Should.ThrowAsync<DomainValidationException>(
            () => handler.Handle(new CreateProductCommand("Pollo", -1m, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("product.price_negative");
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateProduct_changes_price_and_description()
    {
        var create = new CreateProductHandler(_products, _currentUser, _unitOfWork);
        var created = await create.Handle(new CreateProductCommand("Pollo", 150m, null), TestContext.Current.CancellationToken);

        var handler = new UpdateProductHandler(_products, _currentUser, _unitOfWork);
        var updated = await handler.Handle(
            new UpdateProductCommand(created.ProductId, "Pollo asado", 175m, "Nuevo"),
            TestContext.Current.CancellationToken);

        updated.UnitPrice.ShouldBe(175m);
        updated.Description.ShouldBe("Nuevo");
        _products.Items.Single().UnitPrice.Amount.ShouldBe(175m);
    }

    [Fact]
    public async Task UpdateProduct_unknown_throws_not_found()
    {
        var handler = new UpdateProductHandler(_products, _currentUser, _unitOfWork);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new UpdateProductCommand(Guid.NewGuid(), "X", 10m, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("product.not_found");
    }

    [Fact]
    public async Task Deactivate_and_activate_toggle_the_flag_with_one_save_per_use_case()
    {
        var create = new CreateProductHandler(_products, _currentUser, _unitOfWork);
        var created = await create.Handle(new CreateProductCommand("Pollo", 150m, null), TestContext.Current.CancellationToken);
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        var deactivate = new DeactivateProductHandler(_products, _currentUser, _unitOfWork);
        var inactive = await deactivate.Handle(new DeactivateProductCommand(created.ProductId), TestContext.Current.CancellationToken);
        inactive.IsActive.ShouldBeFalse();
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        var activate = new ActivateProductHandler(_products, _currentUser, _unitOfWork);
        var active = await activate.Handle(new ActivateProductCommand(created.ProductId), TestContext.Current.CancellationToken);
        active.IsActive.ShouldBeTrue();
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task ListProducts_filters_by_active_and_pages()
    {
        var create = new CreateProductHandler(_products, _currentUser, _unitOfWork);
        await create.Handle(new CreateProductCommand("Arroz", 80m, null), TestContext.Current.CancellationToken);
        var second = await create.Handle(new CreateProductCommand("Jugo", 45m, null), TestContext.Current.CancellationToken);

        var deactivate = new DeactivateProductHandler(_products, _currentUser, _unitOfWork);
        await deactivate.Handle(new DeactivateProductCommand(second.ProductId), TestContext.Current.CancellationToken);

        var handler = new ListProductsHandler(_products);
        var actives = await handler.Handle(new ListProductsQuery(IsActive: true, Sort: "name"), TestContext.Current.CancellationToken);

        actives.TotalCount.ShouldBe(1);
        actives.Items.Single().Name.ShouldBe("Arroz");

        var all = await handler.Handle(new ListProductsQuery(PageSize: 1), TestContext.Current.CancellationToken);
        all.TotalCount.ShouldBe(2);
        all.TotalPages.ShouldBe(2);
    }

    [Fact]
    public async Task GetProductById_unknown_throws_not_found_and_empty_id_is_validation_error()
    {
        var handler = new GetProductByIdHandler(_products);

        var notFound = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new GetProductByIdQuery(Guid.NewGuid()), TestContext.Current.CancellationToken).AsTask());
        notFound.Code.ShouldBe("product.not_found");

        var invalid = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new GetProductByIdQuery(Guid.Empty), TestContext.Current.CancellationToken).AsTask());
        invalid.Errors.ShouldContain(error => error.Code == "product.id_required");
    }
}
