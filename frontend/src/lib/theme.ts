export type ThemeMode = "system" | "light" | "dark";

export const THEME_KEY = "dp-theme";
export const THEME_MODES: ThemeMode[] = ["system", "light", "dark"];
export const THEME_COLORS = { light: "#f4f4f6", dark: "#0a0a0b" } as const;

// Runs in <head> before first paint so the stored choice never flashes the wrong theme, and
// overrides theme-color so the browser chrome matches; it re-runs once the head tags exist.
export const THEME_INIT_SCRIPT = `try{var m=localStorage.getItem("${THEME_KEY}");if(m==="light"||m==="dark"){document.documentElement.setAttribute("data-theme",m);var c=${JSON.stringify(THEME_COLORS)}[m];var f=function(){document.querySelectorAll('meta[name="theme-color"]').forEach(function(e){if(e.dataset.origMedia===undefined){e.dataset.origMedia=e.getAttribute("media")||"";e.dataset.origColor=e.content}e.removeAttribute("media");e.content=c})};f();document.addEventListener("DOMContentLoaded",f)}}catch(e){}`;

const listeners = new Set<() => void>();

function isMode(v: unknown): v is ThemeMode {
  return v === "system" || v === "light" || v === "dark";
}

export function getStoredTheme(): ThemeMode {
  try {
    const v = localStorage.getItem(THEME_KEY);
    return isMode(v) ? v : "system";
  } catch {
    return "system";
  }
}

export function nextTheme(mode: ThemeMode): ThemeMode {
  return THEME_MODES[(THEME_MODES.indexOf(mode) + 1) % THEME_MODES.length];
}

export function resolveTheme(mode: ThemeMode): "light" | "dark" {
  if (mode !== "system") return mode;
  return typeof window !== "undefined" && window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
}

// next/head emits one theme-color meta per media query; an explicit choice must override both.
function syncThemeColorMeta(mode: ThemeMode) {
  document.querySelectorAll<HTMLMetaElement>('meta[name="theme-color"]').forEach((m) => {
    const orig = m.dataset.origMedia ?? m.getAttribute("media") ?? "";
    m.dataset.origMedia = orig;
    const origColor = m.dataset.origColor ?? m.content;
    m.dataset.origColor = origColor;
    if (mode === "system") {
      if (orig) m.setAttribute("media", orig);
      m.content = origColor;
    } else {
      m.removeAttribute("media");
      m.content = THEME_COLORS[mode];
    }
  });
}

export function applyTheme(mode: ThemeMode) {
  const root = document.documentElement;
  if (mode === "system") root.removeAttribute("data-theme");
  else root.setAttribute("data-theme", mode);
  syncThemeColorMeta(mode);
}

export function setTheme(mode: ThemeMode) {
  try {
    localStorage.setItem(THEME_KEY, mode);
  } catch {
    // Storage can be blocked (private mode); the choice still applies for this page view.
  }
  applyTheme(mode);
  listeners.forEach((l) => l());
}

export function subscribeTheme(cb: () => void) {
  listeners.add(cb);
  const onStorage = (e: StorageEvent) => {
    if (e.key !== null && e.key !== THEME_KEY) return;
    applyTheme(getStoredTheme());
    cb();
  };
  window.addEventListener("storage", onStorage);
  const mq = window.matchMedia("(prefers-color-scheme: dark)");
  mq.addEventListener("change", cb);
  return () => {
    listeners.delete(cb);
    window.removeEventListener("storage", onStorage);
    mq.removeEventListener("change", cb);
  };
}
