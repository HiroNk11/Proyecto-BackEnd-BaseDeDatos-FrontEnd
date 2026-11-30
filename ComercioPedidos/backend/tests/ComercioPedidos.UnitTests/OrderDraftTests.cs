using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;

namespace ComercioPedidos.UnitTests;

public sealed class OrderDraftTests
{
    private static readonly Producto[] Products = [new() { Id = 1, Nombre = "Remera negra L", Precio = 12000, Stock = 3, Activo = true }, new() { Id = 2, Nombre = "Buzo gris M", Precio = 30000, Stock = 5, Activo = true }, new() { Id = 3, Nombre = "Remera negra M", Precio = 12000, Stock = 4, Activo = true }];
    private static Task<ParsedOrderDraft> Parse(string text) => new DeterministicOrderDraftParser().ParseAsync(text, Products.Select(p => new DraftCatalogProduct(p.Id, p.Nombre, "", p.Precio)).ToArray());
    [Fact]
    public async Task ParsesSpanishQuantitiesVariantsAndRealPrices()
    {
        var result = OrderDraftValidator.Validate(1, await Parse("Necesito 3 remeras negras talle L y 2 buzos grises M"), Products);
        Assert.Equal(2, result.ItemsResueltos.Count); Assert.Equal(96000, result.TotalEstimado); Assert.Equal("fallback", result.ParserUtilizado);
    }
    [Fact]
    public async Task ShortageAndUnknownProductsDoNotChangeInventory()
    {
        var result = OrderDraftValidator.Validate(1, await Parse("5 remeras negras L, 2 telescopios"), Products);
        Assert.Single(result.ItemsConAdvertencia); Assert.Contains("hay 3", result.ItemsConAdvertencia[0].Warnings[0]); Assert.Single(result.ItemsNoReconocidos); Assert.Equal(0, result.TotalEstimado); Assert.Equal(3, Products[0].Stock);
    }
    [Fact]
    public async Task AmbiguousVariantsRequireExplicitSelection()
    {
        var result = OrderDraftValidator.Validate(1, await Parse("2 remeras negras"), Products);
        Assert.Equal("ambiguo", Assert.Single(result.ItemsConAdvertencia).Estado); Assert.Equal(2, result.ItemsConAdvertencia[0].Candidatos.Count);
    }
    [Fact]
    public async Task RepeatedProductsAreAggregatedBeforeCheckingStock()
    {
        var result = OrderDraftValidator.Validate(1, await Parse("2 remeras negras L, 2 remeras negras L"), Products);
        Assert.Equal(4, Assert.Single(result.ItemsConAdvertencia).Cantidad); Assert.Empty(result.ItemsResueltos);
    }
    [Fact]
    public async Task TypoIsMatchedConservatively()
    {
        Assert.Equal(1, Assert.Single((await Parse("2 remerra negra L")).Items).ProductoId);
    }
    [Fact]
    public void InventedIdsAreNeverAccepted()
    {
        var result = OrderDraftValidator.Validate(1, new([new("inventado", 1, 999, [])], "llm", []), Products);
        Assert.Single(result.ItemsNoReconocidos); Assert.Empty(result.ItemsResueltos);
    }
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidQuantitiesRemainWarnings(int quantity)
    {
        var result = OrderDraftValidator.Validate(1, new([new("remera", quantity, 1, [])], "llm", []), Products);
        Assert.Single(result.ItemsConAdvertencia); Assert.Equal(0, result.TotalEstimado);
    }
    [Fact]
    public void CanonicalFingerprintIgnoresOrderingAndCombinesDuplicateLines()
    {
        var first = new CrearPedidoDto { ClienteId = 1, Detalles = [new() { ProductoId = 1, Cantidad = 2 }, new() { ProductoId = 2, Cantidad = 1 }, new() { ProductoId = 1, Cantidad = 1 }] };
        var second = new CrearPedidoDto { ClienteId = 1, Detalles = [new() { ProductoId = 2, Cantidad = 1 }, new() { ProductoId = 1, Cantidad = 3 }] };
        Assert.Equal(OrderRequestFingerprint.Hash(first), OrderRequestFingerprint.Hash(second)); second.ClienteId = 2; Assert.NotEqual(OrderRequestFingerprint.Hash(first), OrderRequestFingerprint.Hash(second));
    }
}
