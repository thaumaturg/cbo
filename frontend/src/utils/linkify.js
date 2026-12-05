import { find } from "linkifyjs";

/**
 * Split plain text into text and link parts, in order: `{ text }` or `{ text, href }`.
 * URLs are found by linkifyjs, with or without a scheme ("example.org" links to https://example.org).
 */
export const splitLinks = (text) => {
  if (!text) return [];

  const parts = [];
  let last = 0;
  for (const link of find(text, "url", { defaultProtocol: "https" })) {
    if (link.start > last) parts.push({ text: text.slice(last, link.start) });
    parts.push({ text: link.value, href: link.href });
    last = link.end;
  }
  if (last < text.length) parts.push({ text: text.slice(last) });
  return parts;
};
