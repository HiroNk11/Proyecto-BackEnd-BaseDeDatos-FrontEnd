import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// https://vite.dev/config/
export default defineConfig(({ mode }) => ({
  base: process.env.VITE_BASE_PATH || "/",
  plugins: [react()],
  define:
    mode === "showcase"
      ? {
          "import.meta.env.VITE_SHOWCASE": JSON.stringify("true"),
          "import.meta.env.VITE_API_URL": JSON.stringify("/api"),
        }
      : {},
}));
