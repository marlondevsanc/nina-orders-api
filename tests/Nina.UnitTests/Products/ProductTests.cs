using Nina.Domain.Common;
using Nina.Domain.Products;
using Shouldly;

namespace Nina.UnitTests.Products;

public class ProductTests
{
    [Fact]
    public void Create_sets_fields_and_starts_active()
    {
        var product = Product.Create("Pollo asado", 150m, "Con ensalada");

        product.Id.ShouldNotBe(Guid.Empty);
        product.Name.ShouldBe("Pollo asado");
        product.UnitPrice.Amount.ShouldBe(150.00m);
        product.Description.ShouldBe("Con ensalada");
        product.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Create_with_negative_price_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Product.Create("Pollo asado", -1m);
        });

        exception.Code.ShouldBe("product.price_negative");
    }

    [Fact]
    public void Create_with_zero_price_is_allowed()
    {
        var product = Product.Create("Regalo", 0m);

        product.UnitPrice.IsZero.ShouldBeTrue();
    }

    [Fact]
    public void Create_with_empty_name_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Product.Create("  ", 100m);
        });

        exception.Code.ShouldBe("product.name_required");
    }

    [Fact]
    public void Create_trims_name_and_rounds_price()
    {
        var product = Product.Create("  Arroz  ", 99.999m);

        product.Name.ShouldBe("Arroz");
        product.UnitPrice.Amount.ShouldBe(100.00m);
    }

    [Fact]
    public void Update_changes_price_and_description()
    {
        var product = Product.Create("Pollo", 150m);

        product.Update("Pollo especial", 175.5m, "Nuevo");

        product.Name.ShouldBe("Pollo especial");
        product.UnitPrice.Amount.ShouldBe(175.50m);
        product.Description.ShouldBe("Nuevo");
    }

    [Fact]
    public void Update_with_negative_price_throws()
    {
        var product = Product.Create("Pollo", 150m);

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            product.Update("Pollo", -5m);
        });

        exception.Code.ShouldBe("product.price_negative");
    }

    [Fact]
    public void Deactivate_and_activate_toggle_is_active()
    {
        var product = Product.Create("Pollo", 150m);

        product.Deactivate();
        product.IsActive.ShouldBeFalse();

        product.Activate();
        product.IsActive.ShouldBeTrue();
    }
}
