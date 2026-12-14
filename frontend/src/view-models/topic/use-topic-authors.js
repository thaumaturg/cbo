import { LIMITS } from "@/domain/limits.js";
import { byUsername, sameUsername } from "@/utils/username.js";
import { computed, ref, watch } from "vue";

const SERVER_AUTHOR_FIELD = /^authors\[(\d+)\]\.username$/;

// Server errors for the author rows, keyed by the index in the sent list
const toAuthorErrors = (errors = {}) => {
  const byIndex = {};
  for (const [field, messages] of Object.entries(errors)) {
    const match = SERVER_AUTHOR_FIELD.exec(field);
    if (match) byIndex[match[1]] = messages.join(" ");
  }
  return byIndex;
};

/**
 * The topic's authors list for `useTopicViewModel`: its rows, adding authors from the friend picker, as the owner or
 * by username, removing them, the limit and duplicate checks, and the server's errors for the list.
 * @param {Object} inputs
 * @param {() => Object | null} inputs.topic - The topic as last loaded or saved; null on /topics/new
 * @param {() => string | null} inputs.currentUsername - The signed-in user's username
 */
export function useTopicAuthors({ topic, currentUsername }) {
  // The people who wrote the topic, as `{ username }`, in the order sent to the server. The owner is one of them only
  // when they wrote it too: a new topic starts with them, and they can remove and re-add themselves (ADR-0006)
  const authors = ref([]);
  const newAuthorUsername = ref("");
  const addAuthorError = ref(null);
  const authorErrors = ref({}); // author index -> message
  const authorListError = ref(null); // the server's error about the list as a whole, such as too many authors

  const clearAuthorErrors = () => {
    authorErrors.value = {};
    authorListError.value = null;
  };

  const canAddAuthor = computed(() => authors.value.length < LIMITS.topics.authorsMax);

  const ownerUsername = computed(
    () => topic()?.authors.find((author) => author.isOwner)?.username ?? currentUsername(),
  );

  const createInitialAuthors = () => (currentUsername() ? [{ username: currentUsername() }] : []);

  const isListed = (username) => authors.value.some((author) => sameUsername(author.username, username));

  const ownerIsListed = computed(() => isListed(ownerUsername.value));

  // Listed by username, which is also how the server orders them
  const authorRows = computed(() =>
    authors.value.map((author, index) => ({ username: author.username, authorIndex: index })).sort(byUsername),
  );

  // Whom the friend picker doesn't suggest
  const addedUsernames = computed(() => authors.value.map((author) => author.username));

  const pushAuthor = (username) => {
    authors.value.push({ username });
    clearAuthorErrors();
    addAuthorError.value = null;
  };

  // The picker already leaves out the listed authors
  const pickAuthor = (friend) => {
    if (canAddAuthor.value) pushAuthor(friend.username);
  };

  const addOwner = () => {
    if (canAddAuthor.value && !ownerIsListed.value) pushAuthor(ownerUsername.value);
  };

  // Only local checks; the server checks that the account exists on Save
  const addAuthorByUsername = () => {
    if (!canAddAuthor.value) return;
    const username = newAuthorUsername.value.trim();

    if (!username) {
      addAuthorError.value = "Username is required.";
    } else if (isListed(username)) {
      addAuthorError.value = "This account is already in the list.";
    } else {
      pushAuthor(username);
      newAuthorUsername.value = "";
    }
  };

  const removeAuthor = (index) => {
    authors.value.splice(index, 1);
    clearAuthorErrors();
  };

  watch(newAuthorUsername, () => {
    addAuthorError.value = null;
  });

  // Shows the saved topic's authors, or just the current user when `savedTopic` is null, with no errors
  const resetAuthors = (savedTopic) => {
    authors.value = savedTopic
      ? savedTopic.authors.filter((author) => author.isAuthor).map((author) => ({ username: author.username }))
      : createInitialAuthors();
    clearAuthorErrors();
    newAuthorUsername.value = "";
    addAuthorError.value = null;
  };

  // Returns the API fields whose messages it shows, so that the banner leaves them out
  const applyAuthorServerErrors = (errors) => {
    authorErrors.value = toAuthorErrors(errors);
    authorListError.value = errors?.authors?.join(" ") || null;
    return Object.keys(errors ?? {}).filter((field) => field === "authors" || SERVER_AUTHOR_FIELD.test(field));
  };

  return {
    authors,
    newAuthorUsername,
    addAuthorError,
    authorErrors,
    authorListError,
    canAddAuthor,
    ownerUsername,
    ownerIsListed,
    authorRows,
    addedUsernames,
    pickAuthor,
    addOwner,
    addAuthorByUsername,
    removeAuthor,
    resetAuthors,
    applyAuthorServerErrors,
  };
}
