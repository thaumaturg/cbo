const DATE_TIME_FORMAT = new Intl.DateTimeFormat(undefined, {
  year: "numeric",
  month: "numeric",
  day: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
});

/**
 * A timestamp in the user's time zone: the date as their locale writes it, then 24-hour hours and minutes.
 * @param {string} timestamp - An ISO timestamp from the API
 * @returns {string} Such as "12/24/2026, 14:05"
 */
export const formatDateTime = (timestamp) => DATE_TIME_FORMAT.format(new Date(timestamp));
