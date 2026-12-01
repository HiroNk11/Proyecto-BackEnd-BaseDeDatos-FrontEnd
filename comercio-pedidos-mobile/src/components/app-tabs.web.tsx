import { useEffect } from "react";
import { ui } from "@/constants/commerce";
import {
  Tabs,
  TabList,
  TabSlot,
  TabTrigger,
  type TabTriggerSlotProps,
} from "expo-router/ui";
import { Pressable, StyleSheet, Text, View } from "react-native";
function TabButton({ children, isFocused, ...props }: TabTriggerSlotProps) {
  return (
    <Pressable
      {...props}
      accessibilityRole="tab"
      accessibilityState={{ selected: isFocused }}
      style={[s.tab, isFocused && s.active]}
    >
      <Text style={[s.text, isFocused && s.selected]}>{children}</Text>
    </Pressable>
  );
}
export default function AppTabs() {
  useEffect(() => {
    document.title = "ComercioPedidos � Gesti�n comercial";
  }, []);
  return (
    <Tabs style={s.root}>
      <TabList asChild>
        <View
          style={s.nav}
          accessibilityRole="tablist"
          accessibilityLabel="Navegaci�n principal"
        >
          {[
            { name: "index", href: "/" as const, label: "Productos" },
            { name: "clientes", href: "/clientes" as const, label: "Clientes" },
            { name: "pedidos", href: "/pedidos" as const, label: "Pedidos" },
            { name: "stock", href: "/stock" as const, label: "Stock" },
          ].map((tab) => (
            <TabTrigger key={tab.name} name={tab.name} href={tab.href} asChild>
              <TabButton>{tab.label}</TabButton>
            </TabTrigger>
          ))}
        </View>
      </TabList>
      <TabSlot style={s.root} />
    </Tabs>
  );
}
const s = StyleSheet.create({
  root: { flex: 1 },
  nav: {
    flexDirection: "row",
    gap: 6,
    padding: 10,
    backgroundColor: ui.surface,
    borderBottomWidth: 1,
    borderColor: ui.line,
  },
  tab: {
    flex: 1,
    minHeight: 44,
    paddingHorizontal: 6,
    paddingVertical: 12,
    borderRadius: 7,
    alignItems: "center",
    justifyContent: "center",
  },
  active: { backgroundColor: ui.surfaceMuted },
  text: { fontSize: 13, color: ui.muted },
  selected: { fontWeight: "700", color: ui.accentFg },
});
