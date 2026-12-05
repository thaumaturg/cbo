# Read-only free text is shown as linkified text

Users paste links into free text: tournament and topic descriptions, and a question's text, answer and comment. They need to open those links, above all the tournament creator on the match page, who reads the topic while recording a round's answers. A link inside a `<textarea>` can't be clicked, whether the box is `disabled` or `readonly`. So free text a user can't edit is never shown in a text box:

- Wherever free text is displayed, it goes through `LinkifiedText.vue`. It keeps line breaks and spacing as typed and turns URLs into links that open in a new tab, so following one can't lose unsaved work on the page. URLs are found by `linkifyjs`, with or without a scheme: `www.example.com` and `example.org` link to `https://`. Plain text stays text (no `v-html`), so the input can't inject markup.
- A form field for free text uses `TextareaField.vue` instead of PrimeVue's `Textarea`. With `read-only` set it shows the value as `LinkifiedText` in a box styled like a disabled field; otherwise it is the regular `Textarea`, and `disabled` still works for short waits such as saving.

## Considered options

- **Markdown with link labels (`[label](url)`)**: nicer text, but it needs a renderer and HTML sanitizing, and existing text with `*` or `_` would start rendering differently. Bare URLs cover what users asked for.
- **PrimeVue's `Editor`**: it has links, but it needs Quill and stores HTML instead of plain text, which changes stored data, import and sanitizing. PrimeVue has nothing that finds links in plain text.
- **A hand-written URL pattern**: about as much code as calling `linkifyjs`, but limited to `http(s)://` links. Users paste links without a scheme too.
- **Only scheme and `www.` links**: avoids false links, but misses `example.org`. We chose to catch plain domains.
- **A read-only view of the whole form**: titles, numbers, dropdowns and toggles would show as text too. Links aren't expected there, so they stay disabled inputs, and the change stays limited to free text.

## Consequences

- A new free-text field should use `TextareaField` in forms and `LinkifiedText` everywhere else, not `{{ text }}` or a disabled `Textarea`.
- The qualification layout is configuration, not prose, so it stays a disabled `Textarea`.
- Words that end like a domain become links, such as `readme.md` or `archive.zip` (`.md` and `.zip` are real top-level domains). Abbreviations and names like `e.g.`, `U.S.A.`, `St.Petersburg` and `Vue.js` stay text. If false links bother users, `splitLinks` in `utils/linkify.js` can ignore links without a scheme or `www.`.
- Emails stay plain text.
