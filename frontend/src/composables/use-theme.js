import { ref } from "vue";

/** Class on <html> that switches PrimeVue (darkModeSelector) and Tailwind's `dark:` variant to dark. */
export const DARK_MODE_CLASS = "app-dark";

const STORAGE_KEY = "theme";

const readInitialDark = () => {
  const stored = localStorage.getItem(STORAGE_KEY);
  if (stored === "dark" || stored === "light") {
    return stored === "dark";
  }
  return window.matchMedia("(prefers-color-scheme: dark)").matches;
};

const isDark = ref(readInitialDark());

const apply = () => {
  document.documentElement.classList.toggle(DARK_MODE_CLASS, isDark.value);
};

/**
 * Apply the saved theme, or the system one when none was saved. Call once before mounting the app.
 */
export const initializeTheme = () => {
  apply();
};

/**
 * Light/dark theme shared across the app. The choice is saved in localStorage.
 * @returns {{
 *   isDark: import("vue").Ref<boolean>,
 *   toggleTheme: () => void,
 * }}
 */
export function useTheme() {
  const toggleTheme = () => {
    isDark.value = !isDark.value;
    localStorage.setItem(STORAGE_KEY, isDark.value ? "dark" : "light");
    apply();
  };

  return { isDark, toggleTheme };
}
