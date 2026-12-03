import { useCallback, useRef, useState, type FormEvent } from "react";
import { useResource } from "../hooks/useResource";
import { obtenerResumen, descargarReporte } from "../services/reporteService";
import { obtenerProductos } from "../services/productoService";
import type {
  ReporteFiltros,
  ReporteFormato,
  ReporteTipo,
} from "../models/Reporte";
import { reportBar, reportFilterError, reportRange } from "../lib/reports";
import { orderStates, stateLabel } from "../lib/lifecycle";
import { errorMessage } from "../lib/problem";
import ResourceState from "../components/ui/ResourceState";
import StatusBadge from "../components/ui/StatusBadge";
import "../styles/reportes.css";

const money = (value: number) =>
  new Intl.NumberFormat("es-AR", { style: "currency", currency: "ARS" }).format(
    value,
  );
export default function Reportes() {
  const [filters, setFilters] = useState<ReporteFiltros>(() => reportRange(30));
  const [applied, setApplied] = useState(filters);
  const [preset, setPreset] = useState("30");
  const load = useCallback(() => obtenerResumen(applied), [applied]);
  const report = useResource(load);
  const products = useResource(obtenerProductos);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [downloading, setDownloading] = useState("");
  const lock = useRef(false);
  const data = report.data;
  function apply(event: FormEvent) {
    event.preventDefault();
    const invalid = reportFilterError(filters);
    setError(invalid);
    setNotice("");
    if (!invalid) setApplied({ ...filters });
  }
  function range(value: string) {
    setPreset(value);
    setError("");
    setNotice("");
    if (value !== "custom") {
      const next = { ...filters, ...reportRange(Number(value)) };
      setFilters(next);
      setApplied({ ...next });
    }
  }
  async function download(tipo: ReporteTipo, formato: ReporteFormato) {
    if (lock.current || report.loading || !data) return;
    lock.current = true;
    setDownloading(`${tipo}-${formato}`);
    setError("");
    setNotice("");
    try {
      const file = await descargarReporte(tipo, formato, applied);
      const url = URL.createObjectURL(file.blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = file.nombre;
      document.body.append(anchor);
      try {
        anchor.click();
        setNotice(`Archivo preparado: ${file.nombre}`);
      } finally {
        anchor.remove();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      }
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      lock.current = false;
      setDownloading("");
    }
  }
  return (
    <div className="reports-page">
      <div className="page-header">
        <div>
          <h1>Reportes</h1>
          <p>Ventas, pedidos y trazabilidad de inventario en un mismo lugar.</p>
        </div>
        <button
          className="btn btn-secondary"
          disabled={report.loading || !!downloading}
          onClick={report.refresh}
        >
          Actualizar métricas
        </button>
      </div>
      <form className="filters-panel" onSubmit={apply}>
        <fieldset className="reports-filters" disabled={!!downloading}>
          <label>
            Rango de fechas
            <select
              aria-label="Rango de fechas"
              value={preset}
              onChange={(e) => range(e.target.value)}
            >
              <option value="1">Hoy</option>
              <option value="7">Últimos 7 días</option>
              <option value="30">Últimos 30 días</option>
              <option value="custom">Personalizado</option>
            </select>
          </label>
          <label>
            Desde
            <input
              type="date"
              required
              value={filters.desde}
              onChange={(e) => {
                setPreset("custom");
                setFilters({ ...filters, desde: e.target.value });
              }}
            />
          </label>
          <label>
            Hasta
            <input
              type="date"
              required
              value={filters.hasta}
              onChange={(e) => {
                setPreset("custom");
                setFilters({ ...filters, hasta: e.target.value });
              }}
            />
          </label>
          <label>
            Estado
            <select
              aria-label="Estado del reporte"
              value={filters.estado || ""}
              onChange={(e) =>
                setFilters({ ...filters, estado: e.target.value || undefined })
              }
            >
              <option value="">Todos los estados</option>
              {orderStates.map((state) => (
                <option key={state} value={state}>
                  {stateLabel(state)}
                </option>
              ))}
            </select>
          </label>
          <label>
            Producto
            <select
              aria-label="Producto del reporte"
              value={filters.productoId || ""}
              disabled={products.loading}
              onChange={(e) =>
                setFilters({
                  ...filters,
                  productoId: Number(e.target.value) || undefined,
                })
              }
            >
              <option value="">Todos los productos</option>
              {products.data?.map((product) => (
                <option key={product.id} value={product.id}>
                  {product.nombre}
                </option>
              ))}
            </select>
          </label>
          <button className="btn btn-primary" type="submit">
            Aplicar filtros
          </button>
        </fieldset>
        <details className="report-criteria">
          <summary>Criterios de cálculo</summary>
          <p className="reports-note">
            Fechas UTC, extremos incluidos · máximo 366 días. Las exportaciones
            usan el período aplicado al tablero.
          </p>
        </details>
      </form>
      {products.error && (
        <ResourceState error={products.error} onRetry={products.refresh} />
      )}
      {error && (
        <div role="alert" className="error-message">
          {error}
        </div>
      )}
      {notice && (
        <p role="status" className="reports-notice">
          {notice}
        </p>
      )}
      {report.loading || report.error || !data ? (
        <ResourceState
          loading={report.loading}
          error={report.error}
          onRetry={report.refresh}
        />
      ) : (
        <>
          <p className="list-caption">
            Período aplicado: {data.periodo.desde} → {data.periodo.hasta}
          </p>
          <section className="report-kpis" aria-label="Indicadores operativos">
            {[
              {
                label: "Total facturado",
                value: money(data.totalFacturado),
                note: "Confirmados y entregados",
              },
              {
                label: "Ticket promedio",
                value: money(data.ticketPromedio),
                note: "Por pedido incluido en ventas",
              },
              {
                label: "Pedidos",
                value: String(data.cantidadPedidos),
                note: "Todos los estados filtrados",
              },
              {
                label: "Tasa de cancelación",
                value: `${data.tasaCancelacion.toLocaleString("es-AR")}%`,
                note: "Cancelados / pedidos filtrados",
              },
              {
                label: "Ítems con stock bajo",
                value: String(data.itemsStockBajo),
                note: "Existencias actuales, productos activos",
              },
            ].map((kpi) => (
              <article className="report-kpi" key={kpi.label}>
                <h2>{kpi.label}</h2>
                <strong>{kpi.value}</strong>
                <small>{kpi.note}</small>
              </article>
            ))}
          </section>
          <details className="report-criteria">
            <summary>Cómo se calcula la rotación</summary>
            <p className="reports-note">
              Importes operativos, sin emisión fiscal. Se cuentan únicamente
              Confirmado y Entregado; se excluyen Pendiente, En preparación,
              Enviado y Cancelado. Al filtrar un producto, los importes incluyen
              solo sus líneas y el ticket se calcula por pedido coincidente.
              Stock bajo no depende de fecha ni estado.
            </p>
          </details>
          {!data.cantidadPedidos && (
            <ResourceState empty="No hay pedidos para este período" />
          )}
          <div className="reports-panels">
            <section className="report-panel">
              <h2>Top 5 productos vendidos</h2>
              <p>Ordenados por unidades · importe a precios del pedido.</p>
              {!data.topProductos.length ? (
                <p>
                  No hay ventas confirmadas o entregadas. Probá otro período.
                </p>
              ) : (
                <ol className="report-bars">
                  {data.topProductos.map((product) => (
                    <li key={product.productoId}>
                      <div>
                        <strong>{product.nombre}</strong>
                        <span>
                          {product.unidadesVendidas} u. ·{" "}
                          {money(product.importe)}
                        </span>
                      </div>
                      <div className="report-track" aria-hidden="true">
                        <span
                          style={{
                            width: `${reportBar(product.importe, Math.max(...data.topProductos.map((p) => p.importe)))}%`,
                          }}
                        />
                      </div>
                      <small>
                        Stock medio: {product.stockPromedio ?? "—"} · Rotación:{" "}
                        {product.rotacionStock === null
                          ? "—"
                          : `${product.rotacionStock.toLocaleString("es-AR")}×`}
                      </small>
                    </li>
                  ))}
                </ol>
              )}
              <details className="report-criteria">
                <summary>Lectura de importes por estado</summary>
                <p className="reports-note">
                  Rotación = unidades vendidas / stock medio de apertura y
                  cierre, reconstruido del historial. Es un indicador de
                  unidades disponibles; no es rotación contable por costo. Sin
                  historial o con stock medio cero se muestra —.
                </p>
              </details>
            </section>
            <section className="report-panel">
              <h2>Pedidos por estado</h2>
              <div className="table-container">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Estado</th>
                      <th>Pedidos</th>
                      <th>Importe de líneas</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.pedidosPorEstado.map((state) => (
                      <tr key={state.estado}>
                        <td>
                          <StatusBadge estado={state.estado} />
                        </td>
                        <td>{state.cantidad}</td>
                        <td>{money(state.importe)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <details className="report-criteria">
                <summary>Alcance de la exportación</summary>
                <p className="reports-note">
                  El importe por estado muestra líneas de pedidos; no todos esos
                  estados cuentan como facturación.
                </p>
              </details>
            </section>
          </div>
          <section className="report-panel" aria-label="Exportar reportes">
            <h2>Descargas</h2>
            <p>
              Archivos con encabezados en español. CSV UTF-8 compatible con
              Excel o libro XLSX con columnas numéricas.
            </p>
            <div className="report-downloads">
              {(["pedidos", "movimientos-stock"] as const).map((tipo) => (
                <div key={tipo}>
                  <h3>
                    {tipo === "pedidos" ? "Pedidos" : "Movimientos de stock"}
                  </h3>
                  {(["csv", "xlsx"] as const).map((formato) => (
                    <button
                      key={formato}
                      className="btn btn-secondary"
                      disabled={!!downloading}
                      onClick={() => void download(tipo, formato)}
                    >
                      {downloading === `${tipo}-${formato}` && (
                        <span className="spinner" />
                      )}
                      Exportar{" "}
                      {tipo === "pedidos" ? "Pedidos" : "Movimientos de Stock"}{" "}
                      {formato === "csv" ? "CSV" : "Excel"}
                    </button>
                  ))}
                </div>
              ))}
            </div>
            <details className="report-criteria">
              <summary>Alcance de la exportación</summary>
              <p className="reports-note">
                Con filtro de estado, los movimientos incluyen solo aquellos
                asociados a pedidos en ese estado actual. Sin él también se
                incluyen ingresos y ajustes manuales.
              </p>
            </details>
          </section>
        </>
      )}
    </div>
  );
}
