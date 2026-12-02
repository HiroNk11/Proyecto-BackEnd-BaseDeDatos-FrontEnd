using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Rules;

namespace ComercioPedidos.UnitTests;

public sealed class AiPreviewPolicyTests
{
    [Fact]
    public void GuardUsesStrictLengthAndNormalizesHarmlessWhitespace()
    {
        Assert.Equal("2 remeras negras\n3 buzos", OrderDraftScopeGuard.Validate(" 2\tremeras negras\r\n3 buzos "));
        Assert.Equal(400, OrderDraftScopeGuard.Validate("2 remeras " + new string('a', 390)).Length);
        Assert.Throws<AssistantInputException>(() => OrderDraftScopeGuard.Validate("2 remeras " + new string('a', 392)));
    }
}
