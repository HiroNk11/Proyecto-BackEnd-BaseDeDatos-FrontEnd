import { ui } from "@/constants/commerce";
import OrderDraftModal from "../components/OrderDraftModal";
import type { CrearPedido } from "../models/Pedido";
import { availability } from "../lib/lifecycle";
import NuevoPedidoModal from "../components/NuevoPedidoModal";
import ResourceState from "../components/ResourceState";
import { errorMessage } from "../lib/problem";
import { useEffect, useState } from "react";
import { FlatList, Pressable, StyleSheet, Text, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";

import type { Producto } from "../models/Producto";
import { obtenerProductos } from "../services/productoService";

export default function ProductosScreen() {
  const [assisting, setAssisting] = useState(false);
  const [initialDraft, setInitialDraft] = useState<CrearPedido | undefined>();
  const [checkout, setCheckout] = useState(false);
  const [success, setSuccess] = useState("");
  const [productos, setProductos] = useState<Producto[]>([]);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState("");
  const [actualizando, setActualizando] = useState(false);
  const [recarga, setRecarga] = useState(0);

  const actualizarProductos = () => {
    if (cargando || actualizando) {
      return;
    }

    setError("");
    setActualizando(true);
    setRecarga((valor) => valor + 1);
  };

  useEffect(() => {
    let activo = true;

    obtenerProductos()
      .then((datos) => {
        if (activo) {
          setProductos(datos);
        }
      })
      .catch((error: unknown) => {
        if (activo) {
          setError(errorMessage(error, "No se pudieron cargar los productos."));
        }
      })
      .finally(() => {
        if (activo) {
          setCargando(false);
          setActualizando(false);
        }
      });

    return () => {
      activo = false;
    };
  }, [recarga]);
  return (
    <SafeAreaView style={styles.container} edges={["top", "left", "right"]}>
      <FlatList
        data={productos.filter((p) => p.activo)}
        refreshing={actualizando}
        onRefresh={actualizarProductos}
        keyExtractor={(producto) => producto.id.toString()}
        contentContainerStyle={styles.contenido}
        ListHeaderComponent={
          <View style={styles.encabezado}>
            <Text style={styles.marca}>ComercioPedidos</Text>
            <Text style={styles.titulo}>Productos</Text>
            <Pressable
              accessibilityRole="button"
              style={styles.botonReintentar}
              onPress={() => {
                setInitialDraft(undefined);
                setCheckout(true);
              }}
            >
              <Text style={styles.botonTexto}>Armar pedido</Text>
            </Pressable>
            <Pressable
              accessibilityRole="button"
              style={styles.botonReintentar}
              onPress={() => setAssisting(true)}
            >
              <Text style={styles.botonTexto}>Pedido rápido por texto</Text>
            </Pressable>
            {success.length > 0 && (
              <Text accessibilityRole="alert" style={{ color: ui.successFg }}>
                {success}
              </Text>
            )}
            <Text style={styles.subtitulo}>Consultá precios y existencias</Text>
            <Text style={styles.aviso}>
              {cargando
                ? "Cargando productos..."
                : actualizando
                  ? "Actualizando productos..."
                  : `${productos.length} productos encontrados`}
            </Text>

            {error !== "" && (
              <View style={styles.errorContenedor}>
                <Text style={styles.errorTexto}>{error}</Text>

                {productos.length > 0 && (
                  <Text style={styles.aviso}>
                    Se muestran los últimos datos cargados.
                  </Text>
                )}

                <Pressable
                  accessibilityRole="button"
                  style={styles.botonReintentar}
                  disabled={cargando || actualizando}
                  onPress={actualizarProductos}
                >
                  <Text style={styles.botonTexto}>Reintentar</Text>
                </Pressable>
              </View>
            )}
          </View>
        }
        ListEmptyComponent={
          <ResourceState
            loading={cargando}
            error={error}
            empty="No hay productos en el catálogo"
            onRetry={actualizarProductos}
          />
        }
        renderItem={({ item }) => (
          <View style={styles.tarjeta}>
            <Text style={styles.nombre}>{item.nombre}</Text>

            <Text style={styles.precio}>
              $ {item.precio.toLocaleString("es-AR")}
            </Text>

            <View style={styles.filaStock}>
              <Text style={styles.stock}>Stock: {item.stock} unidades</Text>

              <Text
                style={[
                  styles.estado,
                  item.stock === 0
                    ? styles.sinStock
                    : item.stock <= (item.stockMinimo ?? 0)
                      ? styles.stockBajo
                      : styles.disponible,
                ]}
              >
                {availability(item.stock, item.stockMinimo ?? 0)}
              </Text>
            </View>
          </View>
        )}
      />
      {assisting && (
        <OrderDraftModal
          onClose={() => setAssisting(false)}
          onCheckout={(order) => {
            setInitialDraft(order);
            setAssisting(false);
            setCheckout(true);
          }}
        />
      )}
      {checkout && (
        <NuevoPedidoModal
          initialDraft={initialDraft}
          onCerrar={() => setCheckout(false)}
          onCreado={(id) => {
            setCheckout(false);
            setSuccess(`Pedido #${id} creado.`);
            actualizarProductos();
          }}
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
    padding: 20,
    paddingBottom: 100,
    gap: 14,
  },
  encabezado: {
    marginBottom: 10,
    gap: 6,
  },
  marca: {
    fontSize: 14,
    fontWeight: "600",
    color: ui.accentFg,
  },
  titulo: {
    fontSize: 30,
    fontWeight: "700",
    color: ui.text,
  },
  subtitulo: {
    fontSize: 15,
    color: ui.muted,
  },
  aviso: {
    marginTop: 8,
    fontSize: 12,
    color: ui.muted,
  },
  tarjeta: {
    backgroundColor: ui.surface,
    borderRadius: ui.radius,
    padding: 18,
    gap: 12,
    borderWidth: 1,
    borderColor: ui.line,
  },
  nombre: {
    fontSize: 19,
    fontWeight: "600",
    color: ui.text,
  },
  precio: {
    fontVariant: ["tabular-nums"],
    fontSize: 22,
    fontWeight: "700",
    color: ui.accentFg,
  },
  filaStock: {
    flexDirection: "row",
    alignItems: "center",
    justifyContent: "space-between",
    flexWrap: "wrap",
    gap: 8,
  },
  stock: {
    fontSize: 14,
    color: ui.muted,
  },
  estado: {
    fontSize: 12,
    fontWeight: "600",
    paddingHorizontal: 10,
    paddingVertical: 5,
    borderRadius: ui.radius,
    overflow: "hidden",
  },
  disponible: {
    backgroundColor: ui.successBg,
    color: ui.successFg,
  },
  stockBajo: {
    backgroundColor: ui.warningBg,
    color: ui.warningFg,
  },
  sinStock: {
    backgroundColor: ui.dangerBg,
    color: ui.dangerFg,
  },

  errorContenedor: {
    marginTop: 10,
    padding: 14,
    gap: 10,
    backgroundColor: ui.dangerBg,
    borderRadius: ui.radius,
  },
  errorTexto: {
    color: ui.dangerFg,
    fontSize: 14,
  },
  botonReintentar: {
    alignSelf: "flex-start",
    backgroundColor: ui.accent,
    paddingHorizontal: 16,
    paddingVertical: 10,
    borderRadius: ui.radius,
  },
  botonTexto: {
    color: ui.onAccent,
    fontWeight: "600",
  },
});
