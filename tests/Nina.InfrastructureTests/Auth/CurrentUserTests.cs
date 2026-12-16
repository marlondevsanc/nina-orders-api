using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Exceptions;
using Nina.Domain.Users;
using Nina.Infrastructure.Auth;
using Shouldly;

namespace Nina.InfrastructureTests.Auth;

public class CurrentUserTests
{
    [Fact]
    public void New_current_user_is_anonymous_and_cannot_pass_admin_guard()
    {
        ICurrentUser currentUser = new CurrentUser();

        currentUser.UserId.ShouldBe(Guid.Empty);
        currentUser.IsAuthenticated.ShouldBeFalse();
        currentUser.Role.ShouldBeNull();

        var exception = Should.Throw<AuthenticationException>(() => currentUser.EnsureAdmin());
        exception.Code.ShouldBe("auth.unauthenticated");
    }

    [Fact]
    public void SignIn_exposes_identity_and_role_until_sign_out()
    {
        var currentUser = new CurrentUser();
        var userId = Guid.NewGuid();

        currentUser.SignIn(userId, UserRole.Admin);

        currentUser.UserId.ShouldBe(userId);
        currentUser.IsAuthenticated.ShouldBeTrue();
        currentUser.Role.ShouldBe(UserRole.Admin);
        Should.NotThrow(() => ((ICurrentUser)currentUser).EnsureAdmin());

        currentUser.SignOut();

        currentUser.UserId.ShouldBe(Guid.Empty);
        currentUser.IsAuthenticated.ShouldBeFalse();
        currentUser.Role.ShouldBeNull();
    }

    [Fact]
    public void Authenticated_operator_fails_admin_guard_with_authorization_error()
    {
        var currentUser = new CurrentUser();
        currentUser.SignIn(Guid.NewGuid(), UserRole.Operator);

        var exception = Should.Throw<AuthorizationException>(() => currentUser.EnsureAdmin());
        exception.Code.ShouldBe("auth.forbidden");
    }

    [Fact]
    public void SignIn_rejects_empty_user_and_undefined_role()
    {
        var currentUser = new CurrentUser();

        Should.Throw<ArgumentException>(() => currentUser.SignIn(Guid.Empty, UserRole.Admin));
        Should.Throw<ArgumentOutOfRangeException>(() => currentUser.SignIn(Guid.NewGuid(), (UserRole)99));

        currentUser.IsAuthenticated.ShouldBeFalse();
        currentUser.Role.ShouldBeNull();
    }
}
