using Nina.Domain.Clients;
using Nina.Domain.Common;
using Shouldly;

namespace Nina.UnitTests.Clients;

public class ClientTests
{
    [Fact]
    public void Create_sets_fields_and_starts_active()
    {
        var client = Client.Create("Ana López", "8888-0000", "Casa #1, Managua", "Cliente frecuente");

        client.Id.ShouldNotBe(Guid.Empty);
        client.Name.ShouldBe("Ana López");
        client.Phone.ShouldBe("8888-0000");
        client.Address.ShouldBe("Casa #1, Managua");
        client.Notes.ShouldBe("Cliente frecuente");
        client.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Create_trims_name_and_phone()
    {
        var client = Client.Create("  Ana López  ", "  8888-0000  ");

        client.Name.ShouldBe("Ana López");
        client.Phone.ShouldBe("8888-0000");
    }

    [Fact]
    public void Create_treats_blank_address_and_notes_as_null()
    {
        var client = Client.Create("Ana", "8888", "   ", null);

        client.Address.ShouldBeNull();
        client.Notes.ShouldBeNull();
    }

    [Fact]
    public void Create_with_empty_name_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Client.Create("", "8888-0000");
        });

        exception.Code.ShouldBe("client.name_required");
    }

    [Fact]
    public void Create_with_whitespace_phone_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            Client.Create("Ana", "   ");
        });

        exception.Code.ShouldBe("client.phone_required");
    }

    [Fact]
    public void Update_replaces_contact_data()
    {
        var client = Client.Create("Ana", "8888-0000", "Casa #1");

        client.Update("Ana María", "7777-1111", "Barrio Centro", "Nueva nota");

        client.Name.ShouldBe("Ana María");
        client.Phone.ShouldBe("7777-1111");
        client.Address.ShouldBe("Barrio Centro");
        client.Notes.ShouldBe("Nueva nota");
    }

    [Fact]
    public void Inactive_client_cannot_be_used_in_new_orders()
    {
        var client = Client.Create("Ana", "8888-0000");
        client.Deactivate();

        var exception = Should.Throw<OrderRuleException>(client.EnsureUsableForNewOrder);

        exception.Code.ShouldBe("client.inactive");
    }

    [Fact]
    public void Reactivated_client_can_be_used_again()
    {
        var client = Client.Create("Ana", "8888-0000");
        client.Deactivate();
        client.Activate();

        client.IsActive.ShouldBeTrue();
        Should.NotThrow(client.EnsureUsableForNewOrder);
    }

    [Fact]
    public void Deactivate_and_activate_toggle_is_active()
    {
        var client = Client.Create("Ana", "8888-0000");

        client.Deactivate();
        client.IsActive.ShouldBeFalse();

        client.Activate();
        client.IsActive.ShouldBeTrue();
    }
}
