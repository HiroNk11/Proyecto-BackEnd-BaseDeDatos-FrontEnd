import { useEffect, useState, useSyncExternalStore } from "react";
import {
  getAccessToken,
  getSessionSnapshot,
  subscribeSession,
} from "../../lib/session";
import { applyTheme, readTheme } from "../../lib/theme";
function Header() {
  const [theme, setTheme] = useState(readTheme);
  const [role, setRole] = useState("Sin sesión");
  const session = useSyncExternalStore(
    subscribeSession,
    getSessionSnapshot,
    getSessionSnapshot,
  );
  useEffect(() => {
    let active = true;
    void getAccessToken()
      .then((token) => {
        let label =
          import.meta.env.VITE_SHOWCASE === "true"
            ? "Operador · Demo"
            : "Sin sesión";
        if (token) {
          label = "Rol no informado";
          try {
            const part = token
              .split(".")[1]
              .replace(/-/g, "+")
              .replace(/_/g, "/");
            const claims = JSON.parse(atob(part)) as Record<string, unknown>;
            const roles = Array.isArray(claims.role)
              ? claims.role
              : [claims.role];
            label =
              roles.find(
                (value): value is string =>
                  typeof value === "string" &&
                  ["Admin", "Operador", "Cliente"].includes(value),
              ) || label;
          } catch {
            /* Role is display-only; authorization stays on the server. */
          }
        }
        if (active) setRole(label);
      })
      .catch(() => {
        if (active) setRole("Sin sesión");
      });
    return () => {
      active = false;
    };
  }, [session.revision]);
  return (
    <header className="header">
      <div>
        <h1>Panel de gestión</h1>
        <p>Administración de clientes, productos y pedidos</p>
      </div>
      <div className="header-user">
        <button
          type="button"
          className="theme-toggle"
          aria-label={
            theme === "light" ? "Activar tema oscuro" : "Activar tema claro"
          }
          aria-pressed={theme === "dark"}
          onClick={() => {
            const next = theme === "light" ? "dark" : "light";
            setTheme(next);
            applyTheme(next);
          }}
        >
          <span aria-hidden="true">{theme === "light" ? "◐" : "☀"}</span>
          {theme === "light" ? "Oscuro" : "Claro"}
        </button>
        <div className="user-avatar" aria-hidden="true">
          CP
        </div>
        <div className="session-caption">
          <strong>Sesión de trabajo</strong>
          <span>Sistema ComercioPedidos</span>
          <span className="role-badge" aria-label="Rol activo">
            {role}
          </span>
        </div>
      </div>
    </header>
  );
}
export default Header;
