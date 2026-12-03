import { applyTheme, readTheme } from "./lib/theme";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "./index.css";
import App from "./App.tsx";
import { BrowserRouter, HashRouter } from "react-router-dom";

if (import.meta.env.VITE_SHOWCASE === "true") {
  const { installShowcase } = await import("./demo/bootstrap");
  installShowcase();
}
const Router =
  import.meta.env.VITE_SHOWCASE === "true" ? HashRouter : BrowserRouter;

applyTheme(readTheme());
createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <Router>
      <App />
    </Router>
  </StrictMode>,
);
