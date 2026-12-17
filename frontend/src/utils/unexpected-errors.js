import { UNEXPECTED_ERROR } from "@/utils/error.js";

/**
 * Tell the user about errors nothing caught. Services turn request errors into failure envelopes and nothing else
 * catches, so these are code bugs: each one is logged and shows a generic error toast.
 * Call it after installing PrimeVue's ToastService.
 * @param {import("vue").App} app - The application
 */
export function reportUnexpectedErrors(app) {
  const notify = () =>
    app.config.globalProperties.$toast.add({
      severity: "error",
      summary: "Something Went Wrong",
      detail: UNEXPECTED_ERROR,
      life: 5000,
    });

  // Renders, event handlers, lifecycle hooks and watchers; Vue no longer logs them once a handler is set
  app.config.errorHandler = (error) => {
    console.error(error);
    notify();
  };

  // Promises Vue never sees, such as a confirm dialog's async `accept`; the browser still logs them
  window.addEventListener("unhandledrejection", notify);
}
