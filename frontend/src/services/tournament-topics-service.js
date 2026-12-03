import api from "./api-interceptors.js";
import { apiFailure } from "@/utils/error.js";

export const tournamentTopicsService = {
  /**
   * Get current user's topics for a tournament (for players)
   * @param {string} tournamentId - Tournament ID (GUID)
   * @returns {Promise} - API response with user's topics list
   */
  async getMyTopics(tournamentId) {
    try {
      const response = await api.get(`/Tournaments/${tournamentId}/topics`);
      return { success: true, data: response.data };
    } catch (error) {
      return apiFailure(error, "Failed to fetch topics. Please try again.");
    }
  },

  /**
   * Get every participant's topics for a tournament, grouped by who brought them. Topics the current user may not
   * view yet come with `canView: false` and without title or author count.
   * @param {string} tournamentId - Tournament ID (GUID)
   * @returns {Promise} - API response with all topics list
   */
  async getAllTopics(tournamentId) {
    try {
      const response = await api.get(`/Tournaments/${tournamentId}/topics/all`);
      return { success: true, data: response.data };
    } catch (error) {
      return apiFailure(error, "Failed to fetch all topics. Please try again.");
    }
  },

  /**
   * Set/replace current user's topics for a tournament
   * @param {string} tournamentId - Tournament ID (GUID)
   * @param {Array} topics - Array of topic objects with topicId and priorityIndex
   * @returns {Promise} - API response with updated topics list
   */
  async setMyTopics(tournamentId, topics) {
    try {
      const response = await api.put(`/Tournaments/${tournamentId}/topics`, topics);
      return { success: true, data: response.data };
    } catch (error) {
      return apiFailure(error, "Failed to update topics. Please try again.");
    }
  },

  /**
   * Get a topic of a tournament with its questions, if the current user may view it there
   * @param {string} tournamentId - Tournament ID (GUID)
   * @param {string} topicId - Topic ID (GUID)
   * @returns {Promise} - API response with topic details including questions
   */
  async getTournamentTopic(tournamentId, topicId) {
    try {
      const response = await api.get(`/Tournaments/${tournamentId}/topics/${topicId}`);
      return { success: true, data: response.data };
    } catch (error) {
      return apiFailure(error, "Failed to fetch topic. Please try again.");
    }
  },
};
