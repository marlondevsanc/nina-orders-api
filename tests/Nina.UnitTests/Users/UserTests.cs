using Nina.Domain.Common;
using Nina.Domain.Users;
using Shouldly;

namespace Nina.UnitTests.Users;

public class UserTests
{
    [Fact]
    public void Create_sets_fields_and_starts_active()
    {
        var user = User.Create("Administrador", "admin", "PBKDF2-hash", UserRole.Admin);

        user.Id.ShouldNotBe(Guid.Empty);
        user.Name.ShouldBe("Administrador");
        user.Username.ShouldBe("admin");
        user.PasswordHash.ShouldBe("PBKDF2-hash");
        user.Role.ShouldBe(UserRole.Admin);
        user.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Create_with_empty_name_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            User.Create(" ", "admin", "hash", UserRole.Admin);
        });

        exception.Code.ShouldBe("user.name_required");
    }

    [Fact]
    public void Create_with_empty_username_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            User.Create("Admin", "", "hash", UserRole.Admin);
        });

        exception.Code.ShouldBe("user.username_required");
    }

    [Fact]
    public void Create_with_empty_password_hash_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            User.Create("Admin", "admin", "   ", UserRole.Operator);
        });

        exception.Code.ShouldBe("user.password_hash_required");
    }

    [Fact]
    public void Create_with_undefined_role_throws()
    {
        var exception = Should.Throw<DomainValidationException>(() =>
        {
            User.Create("Admin", "admin", "hash", (UserRole)42);
        });

        exception.Code.ShouldBe("user.role_invalid");
    }

    [Fact]
    public void UpdatePassword_replaces_the_stored_hash()
    {
        var user = User.Create("Admin", "admin", "hash-viejo", UserRole.Admin);

        user.UpdatePassword("hash-nuevo");

        user.PasswordHash.ShouldBe("hash-nuevo");
    }

    [Fact]
    public void UpdatePassword_with_empty_hash_throws()
    {
        var user = User.Create("Admin", "admin", "hash", UserRole.Admin);

        var exception = Should.Throw<DomainValidationException>(() =>
        {
            user.UpdatePassword("");
        });

        exception.Code.ShouldBe("user.password_hash_required");
    }

    [Fact]
    public void ChangeRole_switches_between_valid_roles()
    {
        var user = User.Create("Ana", "ana", "hash", UserRole.Operator);

        user.ChangeRole(UserRole.Admin);

        user.Role.ShouldBe(UserRole.Admin);
    }

    [Fact]
    public void Deactivate_and_activate_toggle_is_active()
    {
        var user = User.Create("Ana", "ana", "hash", UserRole.Operator);

        user.Deactivate();
        user.IsActive.ShouldBeFalse();

        user.Activate();
        user.IsActive.ShouldBeTrue();
    }
}
