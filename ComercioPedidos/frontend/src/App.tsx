import Reportes from "./pages/Reportes";
import { Routes, Route } from "react-router-dom";
import MainLayout from "./components/layout/MainLayout";
import Inicio from "./pages/Inicio";
import Productos from "./pages/productos";
import Clientes from "./pages/clientes";
import Pedidos from "./pages/pedidos";
import MovimientosStock from "./pages/MovimientosStock";
import "./styles/tokens.css";
import "./styles/layout.css";
import "./styles/ui.css";
import "./styles/etapa2.css";
import "./styles/polish.css";
import "./styles/operations.css";

function App() {
  return (
    <Routes>
      <Route element={<MainLayout />}>
        <Route path="/" element={<Inicio />} />
        <Route path="/productos" element={<Productos />} />
        <Route path="/clientes" element={<Clientes />} />
        <Route path="/pedidos" element={<Pedidos />} />
        <Route path="/reportes" element={<Reportes />} />
        <Route path="/movimientos-stock" element={<MovimientosStock />} />
      </Route>
    </Routes>
  );
}

export default App;
