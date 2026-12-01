using ComercioPedidos.Application.Entitites;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace ComercioPedidos.Infrastructure.Data
{
    public partial class ComercioPedidosDbContext : DbContext // representa a contexto de la base de datos
    {
        public ComercioPedidosDbContext(DbContextOptions<ComercioPedidosDbContext> options) //Acá recibiremos la configuración del contexto, entre ella la conexión a SQL Server.
            : base(options) // Le estamos pasando esa configuración a la clase DbContext de Entity Framework.
        {
        }
        public DbSet<Producto> Productos { get; set; } // Le estamos diciendo a Entity Framework: "Quiero trabajar con una colección de objetos Producto, que estará relacionada con una tabla de productos."
        public DbSet<Cliente> Clientes { get; set; }    // Le estamos diciendo a Entity Framework: "Quiero trabajar con una colección de objetos Cliente, que estará relacionada con una tabla de clientes."
        public DbSet<Pedido> Pedidos { get; set; }      // Le estamos diciendo a Entity Framework: "Quiero trabajar con una colección de objetos Pedido, que estará relacionada con una tabla de pedidos."
        public DbSet<DetallePedido> DetallesPedidos { get; set; } // Le estamos diciendo a Entity Framework: "Quiero trabajar con una colección de objetos DetallePedido, que estará relacionada con una tabla de detalles de pedidos."
        public DbSet<MovimientoStock> MovimientosStock { get; set; }  // Le estamos diciendo a Entity Framework: "Quiero trabajar con una colección de objetos MovimientoStock, que estará relacionada con una tabla de movimientos de stock."

        public DbSet<HistorialEstadoPedido> HistorialEstadosPedidos { get; set; }
        public DbSet<IdempotencyRecord> IdempotencyRecords { get; set; }
        public DbSet<OutboxEvent> OutboxEvents { get; set; }
        public DbSet<PagoPedido> PagosPedidos { get; set; }
        public DbSet<WebhookPagoLog> WebhookPagoLogs { get; set; }
        public DbSet<Proveedor> Proveedores { get; set; } // 
        private void PrepareVersions()
        {
            ChangeTracker.DetectChanges();
            PrepareOutboxEvents();
            foreach (var entry in ChangeTracker.Entries<PagoPedido>().Where(e => e.State is EntityState.Added or EntityState.Modified)) entry.Entity.Version = Guid.NewGuid();
            foreach (var entry in ChangeTracker.Entries<Producto>().Where(e => e.State is EntityState.Added or EntityState.Modified)) entry.Entity.Version = Guid.NewGuid();
            foreach (var entry in ChangeTracker.Entries<Pedido>().Where(e => e.State is EntityState.Added or EntityState.Modified)) entry.Entity.Version = Guid.NewGuid();
            if (ChangeTracker.Entries().Any(e => (e.Entity is MovimientoStock or HistorialEstadoPedido or WebhookPagoLog) && e.State is EntityState.Modified or EntityState.Deleted))
                throw new ComercioPedidos.Application.Exceptions.ReglaNegocioException("El historial de auditoría es de solo anexado.");
        }
        public override int SaveChanges(bool acceptAllChangesOnSuccess) { PrepareVersions(); return base.SaveChanges(acceptAllChangesOnSuccess); }
        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        { PrepareVersions(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<PagoPedido>(e =>
            {
                e.HasIndex(p => p.PedidoId).IsUnique();
                e.HasOne<Pedido>().WithMany().HasForeignKey(p => p.PedidoId).OnDelete(DeleteBehavior.Restrict);
                e.Property(p => p.PagoId).HasMaxLength(100); e.HasIndex(p => p.PagoId).IsUnique().HasFilter("[PagoId] IS NOT NULL");
                e.Property(p => p.PreferenciaId).HasMaxLength(200); e.Property(p => p.Proveedor).HasMaxLength(30); e.Property(p => p.EstadoPago).HasMaxLength(30);
                e.Property(p => p.Monto).HasPrecision(18, 2); e.Property(p => p.Moneda).HasMaxLength(3); e.Property(p => p.ExternalReference).HasMaxLength(30);
                e.Property(p => p.MetodoPago).HasMaxLength(100); e.Property(p => p.UltimoWebhookId).HasMaxLength(100); e.Property(p => p.Version).IsConcurrencyToken();
                e.Property(p => p.InitPoint).HasMaxLength(2048); e.Property(p => p.SandboxInitPoint).HasMaxLength(2048);
            });
            modelBuilder.Entity<WebhookPagoLog>(e =>
            {
                e.Property(p => p.NotificationKey).HasMaxLength(200).UseCollation(Database.IsSqlServer() ? "Latin1_General_100_BIN2" : "BINARY"); e.HasIndex(p => p.NotificationKey).IsUnique();
                e.Property(p => p.PaymentId).HasMaxLength(100); e.Property(p => p.Status).HasMaxLength(30); e.Property(p => p.RequestId).HasMaxLength(100); e.Property(p => p.Resultado).HasMaxLength(100); e.Property(p => p.Monto).HasPrecision(18, 2);
            });
            modelBuilder.Entity<IdempotencyRecord>(entity =>
            {
                entity.Property(x => x.IdempotencyKey).HasMaxLength(128).IsUnicode(false).UseCollation(Database.IsSqlServer() ? "Latin1_General_100_BIN2" : "BINARY");
                entity.Property(x => x.UsuarioId).HasMaxLength(200).UseCollation(Database.IsSqlServer() ? "Latin1_General_100_BIN2" : "BINARY");
                entity.Property(x => x.RequestHash).HasMaxLength(64).IsUnicode(false);
                entity.Property(x => x.ResponsePayload).HasMaxLength(64);
                entity.HasIndex(x => new { x.UsuarioId, x.IdempotencyKey }).IsUnique();
                entity.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<OutboxEvent>(entity =>
            {
                entity.HasKey(x => x.EventId);
                entity.Property(x => x.EventType).HasMaxLength(80);
                entity.Property(x => x.EstadoEnvio).HasMaxLength(20);
                entity.HasIndex(x => new { x.EstadoEnvio, x.ProximoIntentoUtc });
            });
            modelBuilder.Entity<Producto>().Property(p => p.Stock).IsConcurrencyToken();
            modelBuilder.Entity<Producto>().Property(p => p.Version).IsConcurrencyToken();
            modelBuilder.Entity<Pedido>().Property(p => p.Version).IsConcurrencyToken();
            modelBuilder.Entity<MovimientoStock>().Property(m => m.TipoMovimiento).HasConversion<string>().HasMaxLength(40);
            modelBuilder.Entity<MovimientoStock>().Property(m => m.UsuarioId).HasMaxLength(200);
            modelBuilder.Entity<MovimientoStock>().HasIndex(m => new { m.ProductoId, m.Fecha, m.Id });
            modelBuilder.Entity<HistorialEstadoPedido>(entity =>
            {
                entity.Property(h => h.EstadoAnterior).HasConversion<string>().HasMaxLength(30);
                entity.Property(h => h.EstadoNuevo).HasConversion<string>().HasMaxLength(30);
                entity.Property(h => h.UsuarioId).HasMaxLength(200);
                entity.HasOne(h => h.Pedido).WithMany(p => p.Historial).HasForeignKey(h => h.PedidoId).OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(h => new { h.PedidoId, h.FechaUtc, h.Id });
            });
            modelBuilder.Entity<Pedido>().Property(p => p.Estado).IsConcurrencyToken();
            modelBuilder.Entity<Producto>(entity =>
            {
                entity.HasKey(p => p.Id);

                entity.Property(p => p.Id)
                    .ValueGeneratedOnAdd();
            });

            modelBuilder.Entity<Cliente>(entity =>
            {
                entity.HasKey(c => c.Id);

                entity.Property(c => c.Id)
                    .ValueGeneratedOnAdd();
            });

            modelBuilder.Entity<Pedido>(entity =>
            {
                entity.HasKey(p => p.Id);
                entity.Property(p => p.Id)
                    .ValueGeneratedOnAdd();
                entity.HasOne(p => p.Cliente) // Configuramos la relación entre Pedido y Cliente
                .WithMany() // Un cliente puede tener muchos pedidos
                .HasForeignKey(p => p.ClienteId); // La clave foránea en Pedido que apunta a Cliente
                entity.Property(p => p.Estado)
                .HasConversion<string>();
            });

            modelBuilder.Entity<DetallePedido>(entity =>
            {
                entity.HasKey(d => d.Id);
                entity.Property(d => d.Id)
                    .ValueGeneratedOnAdd();
                entity.HasOne(d => d.Pedido) // Configuramos la relación entre DetallePedido y Pedido
                .WithMany(p => p.Detalles) // Un pedido puede tener muchos detalles
                .HasForeignKey(d => d.PedidoId); // La clave foránea en DetallePedido que apunta a Pedido
                entity.HasOne(d => d.Producto) // Configuramos la relación entre DetallePedido y Producto
                .WithMany() // Un producto puede estar en muchos detalles de pedidos
                .HasForeignKey(d => d.ProductoId); // La clave foránea en DetallePedido que apunta a Producto
            });

            modelBuilder.Entity<MovimientoStock>()
     .ToTable("MovimientosStock");

            modelBuilder.Entity<MovimientoStock>()
                .HasKey(m => m.Id);

            modelBuilder.Entity<MovimientoStock>()
                .HasOne(m => m.Producto)
                .WithMany(p => p.MovimientosStock)
                .HasForeignKey(m => m.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MovimientoStock>()
                .Property(m => m.Tipo)
                .HasConversion<string>();

            modelBuilder.Entity<MovimientoStock>()
                .Property(m => m.Motivo)
                .HasMaxLength(250);

            modelBuilder.Entity<Proveedor>(entity =>
            {
                entity.ToTable("Proveedores");

                entity.HasKey(p => p.Id);

                entity.Property(p => p.Id)
                    .ValueGeneratedOnAdd();

                entity.Property(p => p.Nombre)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(p => p.Cuit)
                    .HasMaxLength(11);

                entity.Property(p => p.Email)
                    .HasMaxLength(150);

                entity.Property(p => p.Telefono)
                    .HasMaxLength(30);

                entity.Property(p => p.Direccion)
                    .HasMaxLength(250);
            });
        }
    }
}
