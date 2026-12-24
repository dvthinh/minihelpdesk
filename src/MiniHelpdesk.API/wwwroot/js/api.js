const API_BASE = '/api/v1';

let unauthorizedHandler = null;
let pendingRefreshPromise = null;

export function setUnauthorizedHandler(handler) {
    unauthorizedHandler = handler;
}

export class ApiError extends Error {
    constructor(message, status, errors = null) {
        super(message);
        this.name = 'ApiError';
        this.status = status;
        this.errors = errors;
    }
}

export function buildQueryString(params) {
    const qs = new URLSearchParams();
    Object.entries(params || {}).forEach(([key, value]) => {
        if (value !== null && value !== undefined && String(value).trim() !== '') {
            qs.append(key, String(value).trim());
        }
    });
    const str = qs.toString();
    return str ? `?${str}` : '';
}

async function parseErrorResponse(response) {
    let message = `Request failed (${response.status})`;
    let errors = null;
    try {
        const data = await response.json();
        if (data?.errors && typeof data.errors === 'object') {
            errors = data.errors;
            const flat = Object.values(data.errors).flat();
            if (flat.length > 0) {
                message = flat.join(' ');
            } else if (data.detail) {
                message = data.detail;
            }
        } else if (data?.detail) {
            message = data.detail;
        } else if (data?.title) {
            message = data.title;
        }
    } catch {
        // Ignore non-JSON error payloads
    }
    return new ApiError(message, response.status, errors);
}

async function tryRefreshSession() {
    if (!pendingRefreshPromise) {
        pendingRefreshPromise = (async () => {
            try {
                const resp = await fetch(`${API_BASE}/auth/refresh`, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
                    credentials: 'same-origin',
                    body: '{}'
                });
                return resp.ok;
            } catch {
                return false;
            } finally {
                pendingRefreshPromise = null;
            }
        })();
    }

    return pendingRefreshPromise;
}

async function fetchWithRefresh(url, fetchOptions, { skipAuthRedirect = false, skipRefresh = false } = {}) {
    let response = await fetch(url, fetchOptions);

    if (response.status === 401 && !skipRefresh) {
        const refreshed = await tryRefreshSession();
        if (refreshed) {
            response = await fetch(url, fetchOptions);
        }
    }

    if (response.status === 401 && !skipAuthRedirect && typeof unauthorizedHandler === 'function') {
        unauthorizedHandler();
    }

    return response;
}

export async function apiRequest(path, options = {}) {
    const {
        method = 'GET',
        body = null,
        skipAuthRedirect = false,
        skipRefresh = false
    } = options;

    const headers = {
        Accept: 'application/json'
    };

    const fetchOptions = {
        method,
        headers,
        credentials: 'same-origin'
    };

    if (body !== null && body !== undefined) {
        headers['Content-Type'] = 'application/json';
        fetchOptions.body = JSON.stringify(body);
    }

    const isAuthRoute = path.startsWith('/auth/login') || path.startsWith('/auth/refresh') || path.startsWith('/auth/logout');
    const response = await fetchWithRefresh(`${API_BASE}${path}`, fetchOptions, {
        skipAuthRedirect,
        skipRefresh: skipRefresh || isAuthRoute
    });

    if (!response.ok) {
        throw await parseErrorResponse(response);
    }

    if (response.status === 204) {
        return null;
    }

    const contentType = response.headers.get('content-type') || '';
    if (contentType.includes('application/json')) {
        return response.json();
    }

    return response.text();
}

export async function apiUploadFile(path, formData) {
    const response = await fetchWithRefresh(`${API_BASE}${path}`, {
        method: 'POST',
        headers: { Accept: 'application/json' },
        credentials: 'same-origin',
        body: formData
    });

    if (!response.ok) {
        throw await parseErrorResponse(response);
    }

    return response.json();
}

export async function apiDownloadFile(path, fallbackFilename) {
    const response = await fetchWithRefresh(`${API_BASE}${path}`, {
        method: 'GET',
        credentials: 'same-origin'
    });

    if (!response.ok) {
        throw await parseErrorResponse(response);
    }

    const blob = await response.blob();
    const disposition = response.headers.get('content-disposition') || '';
    const utf8Match = disposition.match(/filename\*=UTF-8''([^;]+)/i);
    const plainMatch = disposition.match(/filename="?([^";]+)"?/i);
    const filename = utf8Match
        ? decodeURIComponent(utf8Match[1])
        : (plainMatch ? plainMatch[1] : fallbackFilename);

    const url = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
}
