using Nina.Application.Auth.Commands;
using Nina.Application.Auth.Dtos;
using Nina.Application.Auth.Handlers;
using Nina.Application.Auth.Queries;
using Nina.Application.Common.Exceptions;
using Nina.Domain.Users;
using Nina.UnitTests.Application.Fakes;
using Shouldly;

namespace Nina.UnitTests.Application;

public class AuthUseCaseTests
{
    private readonly FakePasswordHasher _hasher = new();
    private readonly InMemoryUserRepository _users = new();

    private User SeedUser(string username = "ana", string password = "secret123", bool active = true)
    {
        var user = User.Create("Ana López", username, _hasher.Hash(password), UserRole.Operator);
        if (!active)
        {
            user.Deactivate();
        }

        _users.Add(user);
        return user;
    }

    [Fact]
    public async Task Login_with_valid_credentials_returns_identity_without_hash()
    {
        var user = SeedUser();
        var handler = new LoginHandler(_users, _hasher);

        var result = await handler.Handle(new LoginCommand("ana", "secret123"), TestContext.Current.CancellationToken);

        result.UserId.ShouldBe(user.Id);
        result.Username.ShouldBe("ana");
        result.Role.ShouldBe(UserRole.Operator);
        result.GetType().GetProperty("PasswordHash").ShouldBeNull();
    }

    [Fact]
    public async Task Login_with_wrong_password_throws_invalid_credentials()
    {
        SeedUser();
        var handler = new LoginHandler(_users, _hasher);

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => handler.Handle(new LoginCommand("ana", "otra"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.invalid_credentials");
    }

    [Fact]
    public async Task Login_with_unknown_user_uses_the_same_error_code_as_bad_password()
    {
        SeedUser();
        var handler = new LoginHandler(_users, _hasher);

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => handler.Handle(new LoginCommand("nadie", "secret123"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.invalid_credentials");
    }

    [Fact]
    public async Task Login_with_inactive_user_throws_user_inactive()
    {
        SeedUser(active: false);
        var handler = new LoginHandler(_users, _hasher);

        var exception = await Should.ThrowAsync<AuthenticationException>(
            () => handler.Handle(new LoginCommand("ana", "secret123"), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("auth.user_inactive");
    }

    [Fact]
    public async Task Login_with_empty_username_is_a_validation_error()
    {
        var handler = new LoginHandler(_users, _hasher);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new LoginCommand("  ", "secret123"), TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "auth.username_required");
    }

    [Fact]
    public async Task GetUserById_returns_dto_and_never_the_password_hash()
    {
        var user = SeedUser();
        var handler = new GetUserByIdHandler(_users);

        var result = await handler.Handle(new GetUserByIdQuery(user.Id), TestContext.Current.CancellationToken);

        result.UserId.ShouldBe(user.Id);
        result.IsActive.ShouldBeTrue();
        result.GetType().GetProperty("PasswordHash").ShouldBeNull();
    }

    [Fact]
    public async Task GetUserById_unknown_throws_not_found()
    {
        var handler = new GetUserByIdHandler(_users);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => handler.Handle(new GetUserByIdQuery(Guid.NewGuid()), TestContext.Current.CancellationToken).AsTask());

        exception.Code.ShouldBe("user.not_found");
    }

    [Fact]
    public async Task GetUserById_empty_id_is_a_validation_error()
    {
        var handler = new GetUserByIdHandler(_users);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => handler.Handle(new GetUserByIdQuery(Guid.Empty), TestContext.Current.CancellationToken).AsTask());

        exception.Errors.ShouldContain(error => error.Code == "user.id_required");
    }
}
