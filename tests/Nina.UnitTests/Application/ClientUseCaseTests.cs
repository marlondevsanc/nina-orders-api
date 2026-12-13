using Nina.Application.Clients.Commands;
using Nina.Application.Clients.Handlers;
using Nina.Application.Clients.Queries;
using Nina.Application.Common.Exceptions;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class ClientUseCaseTests
{
    private readonly InMemoryClientRepository _clients = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeCurrentUser _currentUser = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));

    [Fact]
    public async Task CreateClient_persists_and_saves_exactly_once()
    {
        var handler = new CreateClientHandler(_clients, _unitOfWork);

        var result = await handler.Handle(
            new CreateClientCommand("Ana López", "8888-0000", "Casa #1", null),
            TestContext.Current.CancellationToken);

        result.Name.ShouldBe("Ana López");
        result.IsActive.ShouldBeTrue();
        _clients.Items.Count.ShouldBe(1);
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateClient_changes_editable_fields_and_saves_once()
    {
        var create = new CreateClientHandler(_clients, _unitOfWork);
        var created = await create.Handle(new CreateClientCommand("Ana", "8888-0000", null, null), TestContext.Current.CancellationToken);
        _unitOfWork.SaveCount.ShouldBe(1);
        _unitOfWork.Reset();

        var handler = new UpdateClientHandler(_clients, _unitOfWork);
        var updated = await handler.Handle(
            new UpdateClientCommand(created.ClientId, "Ana M.", "7777-1111", "Apto. 2", "Nota"),
            TestContext.Current.CancellationToken);

        updated.Name.ShouldBe("Ana M.");
        updated.Phone.ShouldBe("7777-1111");
        updated.Address.ShouldBe("Apto. 2");
        _unitOfWork.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateClient_unknown_throws_not_found()
    {
        var handler = new UpdateClientHandler(_clients, _unitOfWork);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new UpdateClientCommand(Guid.NewGuid(), "Ana", "8888", null, null), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("client.not_found");
        _unitOfWork.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateClient_empty_id_is_a_validation_error()
    {
        var handler = new UpdateClientHandler(_clients, _unitOfWork);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new UpdateClientCommand(Guid.Empty, "Ana", "8888", null, null), TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "client.id_required");
    }

    [Fact]
    public async Task DeactivateClient_marks_the_client_inactive()
    {
        var create = new CreateClientHandler(_clients, _unitOfWork);
        var created = await create.Handle(new CreateClientCommand("Ana", "8888-0000", null, null), TestContext.Current.CancellationToken);

        var handler = new DeactivateClientHandler(_clients, _currentUser, _unitOfWork);
        var result = await handler.Handle(new DeactivateClientCommand(created.ClientId), TestContext.Current.CancellationToken);

        result.IsActive.ShouldBeFalse();
        _clients.Items.Single().IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task GetClientById_returns_the_client_or_throws_not_found()
    {
        var create = new CreateClientHandler(_clients, _unitOfWork);
        var created = await create.Handle(new CreateClientCommand("Ana", "8888-0000", null, null), TestContext.Current.CancellationToken);

        var handler = new GetClientByIdHandler(_clients);
        var found = await handler.Handle(new GetClientByIdQuery(created.ClientId), TestContext.Current.CancellationToken);
        found.Name.ShouldBe("Ana");

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new GetClientByIdQuery(Guid.NewGuid()), TestContext.Current.CancellationToken).AsTask());
        exception.Code.ShouldBe("client.not_found");
    }

    [Fact]
    public async Task ListClients_pages_filters_and_sorts()
    {
        var create = new CreateClientHandler(_clients, _unitOfWork);
        await create.Handle(new CreateClientCommand("Carla", "1111", null, null), TestContext.Current.CancellationToken);
        await create.Handle(new CreateClientCommand("Ana", "2222", null, null), TestContext.Current.CancellationToken);
        await create.Handle(new CreateClientCommand("Berta", "3333", null, null), TestContext.Current.CancellationToken);

        var handler = new ListClientsHandler(_clients);
        var page = await handler.Handle(new ListClientsQuery(Page: 1, PageSize: 2, Sort: "name"), TestContext.Current.CancellationToken);

        page.Items.Count.ShouldBe(2);
        page.TotalCount.ShouldBe(3);
        page.TotalPages.ShouldBe(2);
        page.Items[0].Name.ShouldBe("Ana");
        page.Items[1].Name.ShouldBe("Berta");

        var secondPage = await handler.Handle(new ListClientsQuery(Page: 2, PageSize: 2, Sort: "name"), TestContext.Current.CancellationToken);
        secondPage.Items.Single().Name.ShouldBe("Carla");
    }

    [Fact]
    public async Task ListClients_rejects_invalid_page_and_sort()
    {
        var handler = new ListClientsHandler(_clients);

        var pageException = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new ListClientsQuery(Page: 0), TestContext.Current.CancellationToken).AsTask());
        pageException.Errors.ShouldContain(error => error.Code == "filter.page_invalid");

        var sortException = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new ListClientsQuery(Sort: "email"), TestContext.Current.CancellationToken).AsTask());
        sortException.Errors.ShouldContain(error => error.Code == "list.sort_invalid");
    }
}
