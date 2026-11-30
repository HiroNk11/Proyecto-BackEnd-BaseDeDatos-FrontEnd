export interface DraftCandidate {
  productoId: number;
  nombreProducto: string;
  precioUnitario: number;
  stockDisponible: number;
}
export interface DraftItem {
  textoOriginal: string;
  productoId: number | null;
  nombreProducto: string | null;
  cantidad: number;
  stockDisponible: number;
  precioUnitario: number;
  subtotal: number;
  estado: string;
  warnings: string[];
  candidatos: DraftCandidate[];
}
export interface OrderDraft {
  clienteId: number;
  itemsResueltos: DraftItem[];
  itemsConAdvertencia: DraftItem[];
  itemsNoReconocidos: DraftItem[];
  totalEstimado: number;
  parserUtilizado: "llm" | "fallback";
  warnings: string[];
}
