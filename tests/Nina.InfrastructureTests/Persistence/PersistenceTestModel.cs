using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Nina.Infrastructure.Persistence;
using Shouldly;

namespace Nina.InfrastructureTests.Persistence;

internal static class PersistenceTestModel
{
    public static NinaDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<NinaDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=5432;Database=nina_model_tests;Username=nina;Password=nina;Timeout=1")
            .Options;

        return new NinaDbContext(options);
    }

    public static IModel DesignTimeModel(NinaDbContext context) =>
        context.GetService<IDesignTimeModel>().Model;

    public static IEntityType Entity<T>(NinaDbContext context)
    {
        var entityType = DesignTimeModel(context).FindEntityType(typeof(T));
        entityType.ShouldNotBeNull($"no se encontró la entidad {typeof(T).Name} en el modelo");
        return entityType!;
    }

    public static IProperty Property<T>(NinaDbContext context, string propertyName)
    {
        var property = Entity<T>(context).FindProperty(propertyName);
        property.ShouldNotBeNull($"no se encontró la propiedad {typeof(T).Name}.{propertyName}");
        return property!;
    }
}
