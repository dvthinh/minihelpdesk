export function escapeHtml(value) {
    if (value === null || value === undefined) return '';
    return String(value)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

export function formatDateTime(isoString) {
    if (!isoString) return '—';
    const d = new Date(isoString);
    if (Number.isNaN(d.getTime())) return '—';
    return d.toLocaleString(undefined, {
        year: 'numeric',
        month: 'short',
        day: '2-digit',
        hour: '2-digit',
        minute: '2-digit'
    });
}

export function formatDateShort(isoString) {
    if (!isoString) return '—';
    const d = new Date(isoString);
    if (Number.isNaN(d.getTime())) return '—';
    return d.toLocaleDateString(undefined, {
        year: 'numeric',
        month: 'short',
        day: '2-digit'
    });
}

export function statusBadge(statusName) {
    const safe = escapeHtml(statusName);
    const label = statusName === 'InProgress' ? 'In Progress' : safe;
    return `<span class="badge rounded-pill px-2 py-1 badge-status-${safe}">${label}</span>`;
}

export function priorityBadge(priorityName) {
    const safe = escapeHtml(priorityName);
    return `<span class="badge rounded-pill px-2 py-1 badge-priority-${safe}">${safe}</span>`;
}

export function roleBadge(role) {
    const safe = escapeHtml(role);
    const cls = role === 'Admin'
        ? 'text-bg-primary'
        : role === 'Agent'
            ? 'text-bg-info'
            : 'text-bg-secondary';
    return `<span class="badge rounded-pill ${cls}">${safe}</span>`;
}

export function activeBadge(isActive) {
    return isActive
        ? '<span class="badge rounded-pill text-bg-success bg-opacity-75">Active</span>'
        : '<span class="badge rounded-pill text-bg-secondary">Inactive</span>';
}

export function slaBadge(slaStatus) {
    const safe = escapeHtml(slaStatus || 'OnTrack');
    switch (slaStatus) {
        case 'Breached':
            return '<span class="badge rounded-pill text-bg-danger"><i class="bi bi-alarm-fill me-1"></i>Overdue</span>';
        case 'AtRisk':
            return '<span class="badge rounded-pill text-bg-warning text-dark"><i class="bi bi-clock-fill me-1"></i>At Risk</span>';
        case 'Completed':
            return '<span class="badge rounded-pill text-bg-light border text-muted">SLA Met</span>';
        default:
            return `<span class="badge rounded-pill text-bg-success bg-opacity-75">${safe === 'OnTrack' ? 'On Track' : safe}</span>`;
    }
}

export function formatFileSize(bytes) {
    if (!bytes || bytes < 0) return '0 B';
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function renderLoading(message = 'Loading...') {
    return `
        <div class="text-center py-5 text-muted">
            <div class="spinner-border text-primary mb-2" role="status"></div>
            <div class="small">${escapeHtml(message)}</div>
        </div>
    `;
}

export function renderError(message) {
    return `
        <div class="alert alert-danger d-flex align-items-center gap-2 mb-3" role="alert">
            <i class="bi bi-exclamation-triangle-fill"></i>
            <div>${escapeHtml(message)}</div>
        </div>
    `;
}

export function renderEmpty(title, subtitle = '') {
    return `
        <div class="text-center py-5 text-muted">
            <i class="bi bi-inbox fs-1 d-block mb-2 opacity-50"></i>
            <div class="fw-semibold text-dark">${escapeHtml(title)}</div>
            ${subtitle ? `<div class="small mt-1">${escapeHtml(subtitle)}</div>` : ''}
        </div>
    `;
}

export function showToast(message, type = 'success') {
    const container = document.getElementById('toastContainer');
    if (!container) return;

    const bgClass = type === 'danger'
        ? 'text-bg-danger'
        : type === 'warning'
            ? 'text-bg-warning'
            : type === 'info'
                ? 'text-bg-info'
                : 'text-bg-success';

    const toastEl = document.createElement('div');
    toastEl.className = `toast align-items-center ${bgClass} border-0 shadow`;
    toastEl.setAttribute('role', 'alert');
    toastEl.innerHTML = `
        <div class="d-flex">
            <div class="toast-body small fw-medium">${escapeHtml(message)}</div>
            <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Close"></button>
        </div>
    `;
    container.appendChild(toastEl);

    const toast = new bootstrap.Toast(toastEl, { delay: 3500 });
    toast.show();
    toastEl.addEventListener('hidden.bs.toast', () => toastEl.remove());
}

export function getInitials(fullName) {
    if (!fullName) return 'U';
    const parts = fullName.trim().split(/\s+/);
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}
