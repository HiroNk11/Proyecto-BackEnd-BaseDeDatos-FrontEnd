import http, { API_BASE_URL } from "../services/http";
import { DemoStore } from "./engine";
import { showcaseAdapter } from "./adapter";

export function installShowcase() {
  http.defaults.adapter = showcaseAdapter(new DemoStore(), API_BASE_URL);
}
