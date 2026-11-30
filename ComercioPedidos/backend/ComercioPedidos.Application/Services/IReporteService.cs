using ComercioPedidos.Application.DTO;
namespace ComercioPedidos.Application.Services;

public interface IReporteService
{
    Task<ResumenReporteDto> ResumenAsync(ReporteFiltroDto filtros, CancellationToken cancellationToken);
    Task<ArchivoReporteDto> ExportarPedidosAsync(ReporteFiltroDto filtros, string formato, CancellationToken cancellationToken);
    Task<ArchivoReporteDto> ExportarMovimientosAsync(ReporteFiltroDto filtros, string formato, CancellationToken cancellationToken);
}
