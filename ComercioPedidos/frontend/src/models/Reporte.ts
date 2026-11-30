export interface ReporteFiltros {
  desde: string;
  hasta: string;
  estado?: string;
  productoId?: number;
}
export interface EstadoReporte {
  estado: string;
  cantidad: number;
  importe: number;
}
export interface ProductoVendido {
  productoId: number;
  nombre: string;
  unidadesVendidas: number;
  importe: number;
  stockPromedio: number | null;
  rotacionStock: number | null;
}
export interface ResumenReporte {
  periodo: { desde: string; hasta: string };
  totalFacturado: number;
  ticketPromedio: number;
  cantidadPedidos: number;
  tasaCancelacion: number;
  pedidosPorEstado: EstadoReporte[];
  topProductos: ProductoVendido[];
  itemsStockBajo: number;
}
export type ReporteTipo = "pedidos" | "movimientos-stock";
export type ReporteFormato = "csv" | "xlsx";
