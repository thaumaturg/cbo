import { friendsService } from "@/services/friends-service.js";
import { toFormFailure } from "@/utils/error.js";
import { ref, watch } from "vue";

/**
 * State and submit for a form that adds a friend by username.
 * The server does every check except the blank one (unknown, yourself, already a friend).
 * @returns {{
 *   username: import("vue").Ref<string>,
 *   fieldError: import("vue").Ref<string>,
 *   banner: import("vue").Ref<string>,
 *   isAdding: import("vue").Ref<boolean>,
 *   add: () => Promise<import("@/utils/error.js").ServiceResult | null>,
 * }} - `add` resolves to null when nothing reached the server, else to the service envelope. On success the form
 *   is already reset and `data` is the new friend, `{ accountId, username, addedAt }`; on failure `banner` and
 *   `fieldError` are already set.
 */
export function useAddFriend() {
  const username = ref("");
  const fieldError = ref("");
  const banner = ref("");
  const isAdding = ref(false);

  const reset = () => {
    username.value = "";
    fieldError.value = "";
    banner.value = "";
  };

  const add = async () => {
    const trimmed = username.value.trim();
    banner.value = "";
    fieldError.value = "";

    if (!trimmed) {
      fieldError.value = "Username is required.";
      return null;
    }

    isAdding.value = true;

    try {
      const result = await friendsService.addFriend(trimmed);

      if (result.success) {
        reset();
        return result;
      }

      const failure = toFormFailure(result, ["username"]);
      banner.value = failure.banner;
      fieldError.value = failure.fieldErrors.username ?? "";
      return result;
    } catch (error) {
      banner.value = "An unexpected error occurred. Please try again.";
      console.error("Error adding friend:", error);
    } finally {
      isAdding.value = false;
    }

    return null;
  };

  watch(username, () => {
    fieldError.value = "";
  });

  return { username, fieldError, banner, isAdding, add };
}
