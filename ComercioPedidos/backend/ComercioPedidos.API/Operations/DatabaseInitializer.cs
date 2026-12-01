using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enum;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Data;

namespace ComercioPedidos.API.Operations;

public static class DatabaseInitializer
{
    public static async Task RunAsync(IServiceProvider services, IConfiguration configuration)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ComercioPedidosDbContext>();
        await db.Database.MigrateAsync();
        if (configuration.GetValue<bool>("Database:SeedDemoData")) await SeedDemoAsync(db);
        if (configuration.GetValue<bool>("Database:ProvisionApplicationLogin"))
        {
            var password = configuration["Database:ApplicationPassword"];
            if (password is null || password.Length is < 20 or > 128) throw new InvalidOperationException("Provide a 20–128 character SQL application password through secret configuration.");
            // DDL passwords cannot be used as SQL parameters directly: quote a bounded parameter server-side.
            const string loginSql = "DECLARE @quoted nvarchar(258)=QUOTENAME(@password,CHAR(39)); DECLARE @sql nvarchar(max); IF SUSER_ID(N'comercio_app') IS NULL SET @sql=N'CREATE LOGIN [comercio_app] WITH PASSWORD=N'+@quoted; ELSE SET @sql=N'ALTER LOGIN [comercio_app] WITH PASSWORD=N'+@quoted; EXEC(@sql);";
            await db.Database.ExecuteSqlRawAsync(loginSql, new SqlParameter("@password", SqlDbType.NVarChar, 128) { Value = password });
            await db.Database.ExecuteSqlRawAsync("IF DATABASE_PRINCIPAL_ID(N'comercio_app') IS NULL CREATE USER [comercio_app] FOR LOGIN [comercio_app]; IF IS_ROLEMEMBER(N'db_datareader',N'comercio_app') <> 1 ALTER ROLE [db_datareader] ADD MEMBER [comercio_app]; IF IS_ROLEMEMBER(N'db_datawriter',N'comercio_app') <> 1 ALTER ROLE [db_datawriter] ADD MEMBER [comercio_app];");
        }
    }

    public static async Task SeedDemoAsync(ComercioPedidosDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Never mix demonstration data into a database already containing business data.
        if (await db.Productos.AnyAsync() || await db.Clientes.AnyAsync() || await db.Pedidos.AnyAsync()) return;
        var products = new[]
        {
            new Producto { Nombre = "Remera negra L", Precio = 18500, Stock = 25, StockMinimo = 3, Activo = true },
            new Producto { Nombre = "Buzo gris M", Precio = 42900, Stock = 2, StockMinimo = 3, Activo = true },
            new Producto { Nombre = "Campera azul S", Precio = 68000, Stock = 0, StockMinimo = 2, Activo = true }
        };
        db.Productos.AddRange(products);
        db.Clientes.Add(new Cliente { Nombre = "Cliente", Apellido = "Demostración", Email = "demo@example.invalid", Activo = true });
        foreach (var product in products.Where(product => product.Stock > 0))
            db.MovimientosStock.Add(new MovimientoStock { Producto = product, Tipo = TipoMovimientoStock.Entrada, TipoMovimiento = ClaseMovimientoStock.Ingreso, Cantidad = product.Stock, StockAnterior = 0, StockPosterior = product.Stock, UsuarioId = "sistema:demo-seed", Fecha = DateTime.UtcNow, Motivo = "Carga inicial de demostración explícitamente habilitada" });
        await db.SaveChangesAsync();
        foreach (var product in products.Where(product => product.Stock <= product.StockMinimo)) db.OutboxEvents.Add(OutboxFactory.LowStock(product, 0));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
