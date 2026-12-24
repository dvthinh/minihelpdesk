const API_BASE = '/api/v1';

let unauthorizedHandler = null;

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

export async function apiRequest(path, options = {}) {
    const {
        method = 'GET',
        body = null,
        skipAuthRedirect = false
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

    const response = await fetch(`${API_BASE}${path}`, fetchOptions);

    if (response.status === 401 && !skipAuthRedirect && typeof unauthorizedHandler === 'function') {
        unauthorizedHandler();
    }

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

export async function apiDownloadFile(path, fallbackFilename) {
    const response = await fetch(`${API_BASE}${path}`, {
        method: 'GET',
        credentials: 'same-origin'
    });

    if (response.status === 401 && typeof unauthorizedHandler === 'function') {
        unauthorizedHandler();
    }

    if (!response.ok) {
        throw await parseErrorResponse(response);
    }

    const blob = await response.blob();
    const disposition = response.headers.get('content-disposition') || '';
    const match = disposition.match(/filename="?([^";]+)"?/i);
    const filename = match ? match[1] : fallbackFilename;

    const url = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
}
