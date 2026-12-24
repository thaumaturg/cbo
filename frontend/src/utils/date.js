const DATE_TIME_FORMAT = new Intl.DateTimeFormat("en-GB", {
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
});

/**
 * A timestamp in the user's time zone: dd/mm/yyyy, then 24-hour hours and minutes.
 * @param {string} timestamp - An ISO timestamp from the API
 * @returns {string} Such as "24/12/2026, 14:05"
 */
export const formatDateTime = (timestamp) => DATE_TIME_FORMAT.format(new Date(timestamp));
