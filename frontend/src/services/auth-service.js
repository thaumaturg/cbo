import { jwtDecode } from "jwt-decode";
import api from "./api-interceptors.js";
import { apiFailure, clientFailure } from "@/utils/error.js";

const TOKEN_KEY = "auth_token";

// Tolerance for client clocks running slightly behind the server. A wrong
// "still valid" verdict is harmless: the backend rejects the request with a
// 401 and the response interceptor ends the session.
const CLOCK_SKEW_MS = 60 * 1000;

export const authService = {
  /**
   * Register a new account and store the received JWT, so registering also logs in.
   * @param {Object} userData - User registration data
   * @param {string} userData.email - User email (optional)
   * @param {string} userData.username - Username
   * @param {string} userData.password - Password
   * @param {string} userData.fullName - Full name (optional)
   * @returns {Promise} - Registration response with token
   */
  async register(userData) {
    try {
      const response = await api.post("/Auth/Register", {
        email: userData.email,
        password: userData.password,
        username: userData.username,
        fullName: userData.fullName,
      });

      if (!this.storeToken(response.data?.jwtToken)) {
        return clientFailure("Your account was created, but you couldn't be logged in. Log in to continue.");
      }

      return { success: true, data: response.data };
    } catch (error) {
      return apiFailure(error, "Registration failed. Please try again.");
    }
  },

  /**
   * Log in and store the received JWT.
   * @param {Object} credentials - Login credentials
   * @param {string} credentials.usernameOrEmail - Username or email
   * @param {string} credentials.password - User password
   * @returns {Promise} - Login response with token
   */
  async login(credentials) {
    try {
      const response = await api.post("/Auth/Login", {
        usernameOrEmail: credentials.usernameOrEmail,
        password: credentials.password,
      });

      const token = response.data?.jwtToken;
      if (!this.storeToken(token)) {
        return clientFailure("Received an invalid token from the server. Please try again.");
      }

      return { success: true, data: response.data };
    } catch (error) {
      return apiFailure(error, "Login failed. Please check your credentials.");
    }
  },

  /**
   * Change the current user's password and store the fresh JWT. The change
   * revokes every token of the user, including the one used for this request.
   * @param {Object} passwordData - Password change data
   * @param {string} passwordData.currentPassword - Current password
   * @param {string} passwordData.newPassword - New password
   * @returns {Promise} - Change password response
   */
  async changePassword(passwordData) {
    try {
      const response = await api.post("/Auth/ChangePassword", {
        currentPassword: passwordData.currentPassword,
        newPassword: passwordData.newPassword,
      });

      if (!this.storeToken(response.data?.jwtToken)) {
        return clientFailure("Your password was changed, but the session could not be renewed. Please log in again.");
      }

      return { success: true };
    } catch (error) {
      return apiFailure(error, "Password change failed. Please try again.");
    }
  },

  /**
   * Revoke every token of the current user on all devices. The caller still
   * has to end the local session.
   * @returns {Promise} - Logout everywhere response
   */
  async logoutEverywhere() {
    try {
      await api.post("/Auth/LogoutEverywhere");
      return { success: true };
    } catch (error) {
      return apiFailure(error, "Logging out of all devices failed. Please try again.");
    }
  },

  logout() {
    localStorage.removeItem(TOKEN_KEY);
  },

  /**
   * Store a JWT received from the server if it can be decoded.
   * @param {string} token - JWT token
   * @returns {boolean} - Whether the token was stored
   */
  storeToken(token) {
    if (!token || !this.decodeToken(token)) return false;

    localStorage.setItem(TOKEN_KEY, token);
    return true;
  },

  /**
   * Derive the current user's claims from the stored token.
   * The token is the single source of truth.
   * @returns {Object|null} - Decoded JWT claims or null
   */
  getCurrentUser() {
    const token = localStorage.getItem(TOKEN_KEY);
    if (!token) return null;

    const claims = this.decodeToken(token);
    if (!claims) {
      this.logout();
      return null;
    }

    if (claims.exp && claims.exp * 1000 + CLOCK_SKEW_MS < Date.now()) {
      console.info("JWT token has expired");
      this.logout();
      return null;
    }

    return claims;
  },

  /**
   * Decode a JWT payload without verifying the signature.
   * @param {string} token - JWT token
   * @returns {Object|null} - Decoded token payload
   */
  decodeToken(token) {
    try {
      return jwtDecode(token);
    } catch (error) {
      console.error("Error decoding token:", error);
      return null;
    }
  },
};
