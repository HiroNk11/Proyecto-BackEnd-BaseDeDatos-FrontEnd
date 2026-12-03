import { ui } from "@/constants/commerce";
import { movementLabel } from "../lib/lifecycle";
import { errorMessage } from "../lib/problem";
import { useEffect, useState } from "react";
import { FlatList, Pressable, StyleSheet, Text, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";

import MovimientoStockModal from "@/components/MovimientoStockModal";
import type { MovimientosStockPaginados } from "../models/MovimientoStock";
import type { TipoMovimientoManual } from "../services/movimientoStockService";
import { obtenerMovimientosStock } from "../services/movimientoStockService";

export default function StockScreen() {
  const [tipoManual, setTipoManual] = useState<TipoMovimientoManual | null>(
    null,
  );

  const [mensajeExito, setMensajeExito] = useState("");

  const [datos, setDatos] = useState<MovimientosStockPaginados | null>(null);
  const [pagina, setPagina] = useState(1);
  const [recarga, setRecarga] = useState(0);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState("");

  const actualizar = () => {
    if (cargando) return;

    setError("");
    setCargando(true);
    setRecarga((valor) => valor + 1);
  };

  const cambiarPagina = (nuevaPagina: number) => {
    if (
      cargando ||
      !datos ||
      nuevaPagina < 1 ||
      nuevaPagina > datos.totalPaginas
    ) {
      return;
    }

    setError("");
    setCargando(true);
    setDatos(null);
    setPagina(nuevaPagina);
  };
  const movimientoRegistrado = () => {
    setMensajeExito(
      tipoManual === "Entrada"
        ? "Entrada registrada correctamente."
        : "Salida registrada correctamente.",
    );

    setTipoManual(null);
    setError("");
    setCargando(true);

    if (pagina === 1) {
      setRecarga((valor) => valor + 1);
    } else {
      setDatos(null);
      setPagina(1);
    }
  };
  useEffect(() => {
    let activo = true;

    obtenerMovimientosStock(pagina)
      .then((respuesta) => {
        if (activo) {
          setDatos(respuesta);
        }
      })
      .catch((error: unknown) => {
        if (activo) {
          setError(
            errorMessage(error, "No se pudieron cargar los movimientos."),
          );
        }
      })
      .finally(() => {
        if (activo) {
          setCargando(false);
        }
      });

    return () => {
      activo = false;
    };
  }, [pagina, recarga]);

  return (
    <SafeAreaView style={styles.container} edges={["top", "left", "right"]}>
      <FlatList
        data={datos?.items ?? []}
        keyExtractor={(movimiento) => movimiento.id.toString()}
        contentContainerStyle={styles.contenido}
        refreshing={cargando}
        onRefresh={actualizar}
        ListHeaderComponent={
          <View style={styles.encabezado}>
            <Text style={styles.marca}>ComercioPedidos</Text>
            <Text style={styles.titulo}>Movimientos de stock</Text>
            <View style={styles.fila}>
              <Pressable
                accessibilityRole="button"
                disabled={cargando}
                style={[styles.boton, cargando && styles.deshabilitado]}
                onPress={() => {
                  setMensajeExito("");
                  setTipoManual("Entrada");
                }}
              >
                <Text style={styles.botonTexto}>+ Entrada</Text>
              </Pressable>

              <Pressable
                accessibilityRole="button"
                disabled={cargando}
                style={[
                  styles.boton,
                  { backgroundColor: ui.dangerFg },
                  cargando && styles.deshabilitado,
                ]}
                onPress={() => {
                  setMensajeExito("");
                  setTipoManual("Salida");
                }}
              >
                <Text style={styles.botonTexto}>− Salida</Text>
              </Pressable>
            </View>

            {mensajeExito !== "" && (
              <Text style={{ color: ui.successFg, fontWeight: "600" }}>
                {mensajeExito}
              </Text>
            )}
            <Text style={styles.texto}>
              {cargando
                ? "Cargando movimientos..."
                : datos
                  ? `${datos.totalRegistros} movimientos registrados`
                  : "Consultá las entradas y salidas"}
            </Text>

            {error !== "" && (
              <View style={styles.error}>
                <Text style={styles.errorTexto}>{error}</Text>

                {datos && (
                  <Text style={styles.texto}>
                    Se muestran los últimos datos cargados.
                  </Text>
                )}

                <Pressable
                  accessibilityRole="button"
                  style={styles.boton}
                  disabled={cargando}
                  onPress={actualizar}
                >
                  <Text style={styles.botonTexto}>Reintentar</Text>
                </Pressable>
              </View>
            )}
          </View>
        }
        ListEmptyComponent={
          !cargando && !error ? (
            <Text style={styles.texto}>No hay movimientos en esta página.</Text>
          ) : null
        }
        renderItem={({ item }) => (
          <View style={styles.tarjeta}>
            <View style={styles.fila}>
              <Text style={styles.numero}>Movimiento #{item.id}</Text>

              <Text
                style={[
                  styles.tipo,
                  item.tipo === "Entrada" ? styles.entrada : styles.salida,
                ]}
              >
                {movementLabel(item.tipoMovimiento || item.tipo)}
              </Text>
            </View>

            <Text style={styles.nombre}>{item.nombreProducto}</Text>

            <Text style={styles.texto}>
              {new Date(item.fechaUtc || item.fecha).toLocaleString("es-AR")} ·{" "}
              {item.usuarioId || "Responsable no registrado"}
            </Text>

            <Text style={styles.cantidad}>
              {item.tipo === "Entrada" ? "+" : "-"}
              {item.cantidad} unidades
            </Text>

            <Text style={styles.texto}>
              Stock: {item.stockAnterior} → {item.stockPosterior}
            </Text>

            <Text style={styles.texto}>
              Motivo: {item.motivo || "Sin motivo registrado"}
            </Text>

            <Text style={styles.texto}>
              {item.pedidoId !== null
                ? `Pedido asociado: #${item.pedidoId}`
                : "Movimiento manual"}
            </Text>
          </View>
        )}
        ListFooterComponent={
          datos && datos.totalPaginas > 0 ? (
            <View style={styles.paginacion}>
              <Text style={styles.texto}>
                Página {datos.pagina} de {datos.totalPaginas}
              </Text>

              <View style={styles.fila}>
                <Pressable
                  accessibilityRole="button"
                  disabled={cargando || datos.pagina <= 1}
                  onPress={() => cambiarPagina(datos.pagina - 1)}
                  style={[
                    styles.boton,
                    (cargando || datos.pagina <= 1) && styles.deshabilitado,
                  ]}
                >
                  <Text style={styles.botonTexto}>Anterior</Text>
                </Pressable>

                <Pressable
                  accessibilityRole="button"
                  disabled={cargando || datos.pagina >= datos.totalPaginas}
                  onPress={() => cambiarPagina(datos.pagina + 1)}
                  style={[
                    styles.boton,
                    (cargando || datos.pagina >= datos.totalPaginas) &&
                      styles.deshabilitado,
                  ]}
                >
                  <Text style={styles.botonTexto}>Siguiente</Text>
                </Pressable>
              </View>
            </View>
          ) : null
        }
      />
      {tipoManual !== null && (
        <MovimientoStockModal
          tipo={tipoManual}
          onCerrar={() => setTipoManual(null)}
          onRegistrado={movimientoRegistrado}
        />
      )}
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    backgroundColor: ui.surfaceMuted,
  },
  contenido: {
    flexGrow: 1,
    padding: 20,
    paddingBottom: 100,
    gap: 14,
  },
  encabezado: {
    gap: 8,
    marginBottom: 10,
  },
  marca: {
    color: ui.accentFg,
    fontWeight: "600",
  },
  titulo: {
    fontSize: 28,
    fontWeight: "700",
    color: ui.text,
  },
  texto: {
    fontSize: 14,
    color: ui.muted,
  },
  tarjeta: {
    padding: 18,
    gap: 10,
    borderRadius: ui.radius,
    backgroundColor: ui.surface,
    borderWidth: 1,
    borderColor: ui.line,
  },
  fila: {
    flexDirection: "row",
    justifyContent: "space-between",
    alignItems: "center",
    flexWrap: "wrap",
    gap: 10,
  },
  numero: {
    fontSize: 15,
    fontWeight: "600",
    color: ui.muted,
  },
  nombre: {
    fontSize: 19,
    fontWeight: "600",
    color: ui.text,
  },
  cantidad: {
    fontVariant: ["tabular-nums"],
    fontSize: 22,
    fontWeight: "700",
    color: ui.text,
  },
  tipo: {
    paddingHorizontal: 10,
    paddingVertical: 5,
    borderRadius: ui.radius,
    overflow: "hidden",
    fontSize: 12,
    fontWeight: "600",
  },
  entrada: {
    backgroundColor: ui.successBg,
    color: ui.successFg,
  },
  salida: {
    backgroundColor: ui.dangerBg,
    color: ui.dangerFg,
  },
  paginacion: {
    paddingVertical: 16,
    gap: 14,
  },
  boton: {
    alignSelf: "flex-start",
    paddingHorizontal: 16,
    paddingVertical: 12,
    borderRadius: ui.radius,
    backgroundColor: ui.accent,
  },
  botonTexto: {
    color: ui.onAccent,
    fontWeight: "600",
  },
  deshabilitado: {
    opacity: 0.4,
  },
  error: {
    padding: 14,
    gap: 10,
    borderRadius: ui.radius,
    backgroundColor: ui.dangerBg,
  },
  errorTexto: {
    color: ui.dangerFg,
  },
});
