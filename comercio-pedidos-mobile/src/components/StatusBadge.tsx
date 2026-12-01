import { ui } from "@/constants/commerce";
import { StyleSheet, Text } from "react-native";
const colors: Record<string, { backgroundColor: string; color: string }> = {
  Pendiente: { backgroundColor: ui.warningBg, color: ui.warningFg },
  Confirmado: { backgroundColor: ui.infoBg, color: ui.infoFg },
  "En preparación": { backgroundColor: ui.purpleBg, color: ui.purpleFg },
  EnPreparacion: { backgroundColor: ui.purpleBg, color: ui.purpleFg },
  Enviado: { backgroundColor: ui.cyanBg, color: ui.cyanFg },
  Entregado: { backgroundColor: ui.successBg, color: ui.successFg },
  Cancelado: { backgroundColor: ui.dangerBg, color: ui.dangerFg },
};
export default function StatusBadge({ estado }: { estado: string }) {
  return (
    <Text
      style={[
        s.badge,
        colors[estado] || { backgroundColor: ui.surfaceMuted, color: ui.muted },
      ]}
    >
      {estado === "EnPreparacion" ? "En preparación" : estado}
    </Text>
  );
}
const s = StyleSheet.create({
  badge: {
    alignSelf: "flex-start",
    fontSize: 13,
    fontWeight: "600",
    paddingHorizontal: 11,
    paddingVertical: 7,
    borderRadius: 7,
    overflow: "hidden",
  },
});
