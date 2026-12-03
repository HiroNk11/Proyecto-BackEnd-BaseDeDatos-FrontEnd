import { useState } from "react";
import ConfirmModal from "../components/ui/ConfirmModal";

export default function ShowcaseNotice() {
  const [reset, setReset] = useState(false);
  return (
    <>
      <aside className="showcase-notice" aria-label="Modo demostración">
        <p>
          <strong>Demo interactiva</strong> · Datos ficticios en memoria. IA
          local, pagos simulados y comprobantes no fiscales. Recargar reinicia
          los datos.
        </p>
        <button className="btn btn-secondary" onClick={() => setReset(true)}>
          Restablecer demo
        </button>
      </aside>
      {reset && (
        <ConfirmModal
          titulo="Restablecer demostración"
          mensaje="Se descartarán los cambios de esta sesión y se cargarán los datos ficticios iniciales."
          textoConfirmar="Restablecer"
          onConfirmar={() => window.location.reload()}
          onCancelar={() => setReset(false)}
        />
      )}
    </>
  );
}
