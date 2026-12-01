import { File, Paths } from "expo-file-system";
import * as Sharing from "expo-sharing";
export async function saveReceipt(
  bytes: ArrayBuffer,
  name: string,
): Promise<void> {
  if (!(await Sharing.isAvailableAsync()))
    throw new Error("Este dispositivo no permite compartir archivos PDF.");
  const file = new File(Paths.cache, name);
  file.create({ overwrite: true });
  file.write(new Uint8Array(bytes));
  await Sharing.shareAsync(file.uri, {
    mimeType: "application/pdf",
    UTI: "com.adobe.pdf",
    dialogTitle: "Comprobante de pedido",
  });
}
