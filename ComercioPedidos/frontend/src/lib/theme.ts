export type Theme = "light" | "dark";
export function readTheme(): Theme {
  try {
    return localStorage.getItem("cp-theme") === "dark" ? "dark" : "light";
  } catch {
    return "light";
  }
}
export function applyTheme(theme: Theme) {
  document.documentElement.dataset.theme = theme;
  try {
    localStorage.setItem("cp-theme", theme);
  } catch {
    /* Optional preference storage. */
  }
}
