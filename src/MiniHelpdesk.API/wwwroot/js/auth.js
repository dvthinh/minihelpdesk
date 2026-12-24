import { apiRequest } from './api.js';

let currentUser = null;

export function getCurrentUser() {
    return currentUser;
}

export function clearCurrentUser() {
    currentUser = null;
}

export async function fetchSessionUser() {
    try {
        currentUser = await apiRequest('/auth/me', { skipAuthRedirect: true });
        return currentUser;
    } catch {
        currentUser = null;
        return null;
    }
}

export async function login(email, password) {
    const response = await apiRequest('/auth/login', {
        method: 'POST',
        body: { email, password },
        skipAuthRedirect: true
    });
    currentUser = response.user;
    return currentUser;
}

export async function logout() {
    try {
        await apiRequest('/auth/logout', { method: 'POST', body: {}, skipAuthRedirect: true });
    } finally {
        currentUser = null;
    }
}

export async function revokeAllSessions() {
    try {
        await apiRequest('/auth/revoke-all', { method: 'POST', skipAuthRedirect: true });
    } finally {
        currentUser = null;
    }
}
