import { apiRequest, buildQueryString } from './api.js';
import { getCurrentUser } from './auth.js';
import {
    escapeHtml,
    formatDateShort,
    priorityBadge,
    renderEmpty,
    renderError,
    renderLoading,
    showToast,
    slaBadge,
    statusBadge
} from './utils.js';

const state = {
    pageNumber: 1,
    pageSize: 10,
    keyword: '',
    status: '',
    priority: '',
    categoryId: '',
    dateFrom: '',
    dateTo: '',
    onlyOverdue: '',
    sortBy: 'createdAt',
    sortDir: 'desc'
};

let cachedCategories = [];
let cachedAgents = [];

async function loadMetadata() {
    const user = getCurrentUser();
    const promises = [apiRequest('/categories')];
    if (user?.role === 'Admin') {
        promises.push(apiRequest('/users?isActive=true'));
    }
    const [categories, users] = await Promise.all(promises);
    cachedCategories = categories || [];
    cachedAgents = (users || []).filter((u) => u.role === 'Admin' || u.role === 'Agent');
}

export async function renderTicketsPage(container) {
    container.innerHTML = renderLoading('Loading tickets...');

    try {
        await loadMetadata();
    } catch (error) {
        container.innerHTML = renderError(error.message || 'Failed to load ticket metadata.');
        return;
    }

    container.innerHTML = `
        <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
            <div>
                <h3 class="h5 fw-bold mb-1">Support Tickets</h3>
                <p class="text-muted small mb-0">Search, filter, sort, and manage support requests</p>
            </div>
            <button type="button" id="btnNewTicket" class="btn btn-primary">
                <i class="bi bi-plus-lg me-1"></i>New Ticket
            </button>
        </div>

        <div class="mh-card p-3 mb-3">
            <form id="ticketFilterForm" class="row g-2 align-items-end">
                <div class="col-12 col-md-4 col-xl-3">
                    <label class="form-label small text-muted mb-1">Keyword</label>
                    <input type="text" id="filterKeyword" class="form-control form-control-sm" placeholder="Code, title, description..." value="${escapeHtml(state.keyword)}">
                </div>
                <div class="col-6 col-md-4 col-xl-2">
                    <label class="form-label small text-muted mb-1">Status</label>
                    <select id="filterStatus" class="form-select form-select-sm">
                        <option value="">All Statuses</option>
                        <option value="Open" ${state.status === 'Open' ? 'selected' : ''}>Open</option>
                        <option value="InProgress" ${state.status === 'InProgress' ? 'selected' : ''}>In Progress</option>
                        <option value="Resolved" ${state.status === 'Resolved' ? 'selected' : ''}>Resolved</option>
                        <option value="Closed" ${state.status === 'Closed' ? 'selected' : ''}>Closed</option>
                    </select>
                </div>
                <div class="col-6 col-md-4 col-xl-2">
                    <label class="form-label small text-muted mb-1">Priority</label>
                    <select id="filterPriority" class="form-select form-select-sm">
                        <option value="">All Priorities</option>
                        <option value="Low" ${state.priority === 'Low' ? 'selected' : ''}>Low</option>
                        <option value="Normal" ${state.priority === 'Normal' ? 'selected' : ''}>Normal</option>
                        <option value="High" ${state.priority === 'High' ? 'selected' : ''}>High</option>
                        <option value="Urgent" ${state.priority === 'Urgent' ? 'selected' : ''}>Urgent</option>
                    </select>
                </div>
                <div class="col-6 col-md-4 col-xl-2">
                    <label class="form-label small text-muted mb-1">Category</label>
                    <select id="filterCategory" class="form-select form-select-sm">
                        <option value="">All Categories</option>
                        ${cachedCategories.map((c) => `
                            <option value="${c.id}" ${String(state.categoryId) === String(c.id) ? 'selected' : ''}>${escapeHtml(c.name)}</option>
                        `).join('')}
                    </select>
                </div>
                <div class="col-6 col-md-4 col-xl-1">
                    <label class="form-label small text-muted mb-1">From</label>
                    <input type="date" id="filterDateFrom" class="form-control form-control-sm" value="${escapeHtml(state.dateFrom)}">
                </div>
                <div class="col-6 col-md-4 col-xl-1">
                    <label class="form-label small text-muted mb-1">To</label>
                    <input type="date" id="filterDateTo" class="form-control form-control-sm" value="${escapeHtml(state.dateTo)}">
                </div>
                <div class="col-6 col-md-6 col-xl-2">
                    <label class="form-label small text-muted mb-1">Sort By</label>
                    <select id="filterSortBy" class="form-select form-select-sm">
                        <option value="createdAt" ${state.sortBy === 'createdAt' ? 'selected' : ''}>Created Date</option>
                        <option value="updatedAt" ${state.sortBy === 'updatedAt' ? 'selected' : ''}>Updated Date</option>
                        <option value="priority" ${state.sortBy === 'priority' ? 'selected' : ''}>Priority</option>
                        <option value="status" ${state.sortBy === 'status' ? 'selected' : ''}>Status</option>
                        <option value="slaDueAt" ${state.sortBy === 'slaDueAt' ? 'selected' : ''}>SLA Due Date</option>
                        <option value="ticketCode" ${state.sortBy === 'ticketCode' ? 'selected' : ''}>Ticket Code</option>
                    </select>
                </div>
                <div class="col-6 col-md-6 col-xl-2">
                    <label class="form-label small text-muted mb-1">Order</label>
                    <select id="filterSortDir" class="form-select form-select-sm">
                        <option value="desc" ${state.sortDir === 'desc' ? 'selected' : ''}>Descending</option>
                        <option value="asc" ${state.sortDir === 'asc' ? 'selected' : ''}>Ascending</option>
                    </select>
                </div>
                <div class="col-auto d-flex align-items-center pt-2">
                    <div class="form-check form-check-sm mb-0">
                        <input class="form-check-input" type="checkbox" id="filterOnlyOverdue" ${state.onlyOverdue === 'true' ? 'checked' : ''}>
                        <label class="form-check-label small text-danger fw-medium" for="filterOnlyOverdue">Overdue SLA Only</label>
                    </div>
                </div>
                <div class="col-12 col-xl-auto d-flex gap-2 ms-xl-auto">
                    <button type="submit" class="btn btn-primary btn-sm px-3">
                        <i class="bi bi-search me-1"></i>Apply
                    </button>
                    <button type="button" id="btnResetFilters" class="btn btn-outline-secondary btn-sm">
                        Reset
                    </button>
                </div>
            </form>
        </div>

        <div id="ticketsTableContainer" class="mh-card overflow-hidden"></div>
    `;

    document.getElementById('btnNewTicket').addEventListener('click', () => {
        openTicketFormModal(null, () => fetchAndRenderTable());
    });

    document.getElementById('ticketFilterForm').addEventListener('submit', (e) => {
        e.preventDefault();
        state.keyword = document.getElementById('filterKeyword').value.trim();
        state.status = document.getElementById('filterStatus').value;
        state.priority = document.getElementById('filterPriority').value;
        state.categoryId = document.getElementById('filterCategory').value;
        state.dateFrom = document.getElementById('filterDateFrom').value;
        state.dateTo = document.getElementById('filterDateTo').value;
        state.onlyOverdue = document.getElementById('filterOnlyOverdue').checked ? 'true' : '';
        state.sortBy = document.getElementById('filterSortBy').value;
        state.sortDir = document.getElementById('filterSortDir').value;
        state.pageNumber = 1;
        fetchAndRenderTable();
    });

    document.getElementById('btnResetFilters').addEventListener('click', () => {
        Object.assign(state, {
            pageNumber: 1,
            keyword: '',
            status: '',
            priority: '',
            categoryId: '',
            dateFrom: '',
            dateTo: '',
            onlyOverdue: '',
            sortBy: 'createdAt',
            sortDir: 'desc'
        });
        renderTicketsPage(container);
    });

    await fetchAndRenderTable();
}

async function fetchAndRenderTable() {
    const host = document.getElementById('ticketsTableContainer');
    if (!host) return;
    host.innerHTML = renderLoading('Fetching tickets...');

    try {
        const qs = buildQueryString(state);
        const result = await apiRequest(`/tickets${qs}`);
        const user = getCurrentUser();

        if (!result.items || result.items.length === 0) {
            host.innerHTML = renderEmpty(
                'No matching tickets found',
                'Try adjusting your filters or create a new ticket.'
            );
            return;
        }

        const startItem = (result.pageNumber - 1) * result.pageSize + 1;
        const endItem = Math.min(result.pageNumber * result.pageSize, result.totalCount);

        host.innerHTML = `
            <div class="table-responsive">
                <table class="table table-hover mb-0">
                    <thead>
                        <tr>
                            <th>Code</th>
                            <th>Title</th>
                            <th>Category</th>
                            <th>Priority</th>
                            <th>Status</th>
                            <th>SLA</th>
                            <th>Assigned Agent</th>
                            <th>Created</th>
                            <th class="text-end">Actions</th>
                        </tr>
                    </thead>
                    <tbody>
                        ${result.items.map((t) => {
                            const canEdit = user.role === 'Admin' ||
                                (user.role === 'Agent' && t.statusName !== 'Closed') ||
                                (user.role === 'Requester' && t.createdByUserId === user.id && t.statusName === 'Open');

                            return `
                                <tr>
                                    <td><a href="#/tickets/${t.id}" class="ticket-code-link">${escapeHtml(t.ticketCode)}</a></td>
                                    <td>
                                        <a href="#/tickets/${t.id}" class="text-dark fw-medium text-decoration-none">${escapeHtml(t.title)}</a>
                                        <div class="text-muted" style="font-size: 0.76rem;">By ${escapeHtml(t.createdByName)}</div>
                                    </td>
                                    <td class="small text-muted">${escapeHtml(t.categoryName)}</td>
                                    <td>${priorityBadge(t.priorityName)}</td>
                                    <td>${statusBadge(t.statusName)}</td>
                                    <td>${slaBadge(t.slaStatus)}</td>
                                    <td class="small">${escapeHtml(t.assignedUserName || 'Unassigned')}</td>
                                    <td class="small text-muted">${escapeHtml(formatDateShort(t.createdAt))}</td>
                                    <td class="text-end text-nowrap">
                                        <a href="#/tickets/${t.id}" class="btn btn-sm btn-outline-primary me-1" title="View Details">
                                            <i class="bi bi-eye"></i>
                                        </a>
                                        ${canEdit ? `
                                            <button type="button" class="btn btn-sm btn-outline-secondary btn-edit-ticket" data-id="${t.id}" title="Edit Ticket">
                                                <i class="bi bi-pencil"></i>
                                            </button>
                                        ` : ''}
                                    </td>
                                </tr>
                            `;
                        }).join('')}
                    </tbody>
                </table>
            </div>

            <div class="px-3 py-3 border-top bg-light bg-opacity-50 d-flex flex-wrap align-items-center justify-content-between gap-2">
                <div class="small text-muted">
                    Showing <strong>${startItem}</strong>&ndash;<strong>${endItem}</strong> of <strong>${result.totalCount}</strong> tickets
                </div>
                <div class="d-flex align-items-center gap-2">
                    <select id="ticketPageSizeSelect" class="form-select form-select-sm" style="width: auto;">
                        ${[10, 20, 50].map((size) => `<option value="${size}" ${state.pageSize === size ? 'selected' : ''}>${size} / page</option>`).join('')}
                    </select>
                    <nav aria-label="Ticket pagination">
                        <ul class="pagination pagination-sm mb-0">
                            <li class="page-item ${result.hasPreviousPage ? '' : 'disabled'}">
                                <button class="page-link" data-page="${result.pageNumber - 1}">Previous</button>
                            </li>
                            <li class="page-item disabled">
                                <span class="page-link text-dark">Page ${result.pageNumber} of ${Math.max(1, result.totalPages)}</span>
                            </li>
                            <li class="page-item ${result.hasNextPage ? '' : 'disabled'}">
                                <button class="page-link" data-page="${result.pageNumber + 1}">Next</button>
                            </li>
                        </ul>
                    </nav>
                </div>
            </div>
        `;

        host.querySelectorAll('.btn-edit-ticket').forEach((btn) => {
            btn.addEventListener('click', () => {
                const ticket = result.items.find((x) => String(x.id) === btn.dataset.id);
                if (ticket) {
                    openTicketFormModal(ticket, () => fetchAndRenderTable());
                }
            });
        });

        host.querySelectorAll('.page-link[data-page]').forEach((btn) => {
            btn.addEventListener('click', () => {
                const nextPage = Number(btn.dataset.page);
                if (nextPage >= 1 && nextPage <= result.totalPages) {
                    state.pageNumber = nextPage;
                    fetchAndRenderTable();
                }
            });
        });

        const pageSizeSelect = document.getElementById('ticketPageSizeSelect');
        if (pageSizeSelect) {
            pageSizeSelect.addEventListener('change', (e) => {
                state.pageSize = Number(e.target.value);
                state.pageNumber = 1;
                fetchAndRenderTable();
            });
        }
    } catch (error) {
        host.innerHTML = `<div class="p-3">${renderError(error.message || 'Failed to load tickets.')}</div>`;
    }
}

export async function openTicketFormModal(existingTicket, onSaved) {
    if (cachedCategories.length === 0) {
        await loadMetadata();
    }

    const user = getCurrentUser();
    const isEdit = Boolean(existingTicket);
    const activeCategories = cachedCategories.filter((c) => c.isActive || (isEdit && c.id === existingTicket.categoryId));
    const canChoosePriority = !isEdit || user.role !== 'Requester';
    const canAssignOnCreate = !isEdit && user.role === 'Admin';

    const modalHost = document.getElementById('modalHost');
    modalHost.innerHTML = `
        <div class="modal fade" id="ticketFormModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-lg modal-dialog-centered">
                <div class="modal-content border-0 shadow">
                    <div class="modal-header">
                        <h5 class="modal-title fw-bold">${isEdit ? `Edit Ticket ${escapeHtml(existingTicket.ticketCode)}` : 'Create New Ticket'}</h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <form id="ticketModalForm" novalidate>
                        <div class="modal-body">
                            <div id="ticketModalError" class="alert alert-danger d-none py-2 small"></div>
                            <div class="mb-3">
                                <label class="form-label fw-medium small">Title <span class="text-danger">*</span></label>
                                <input type="text" id="tmTitle" class="form-control" maxlength="200" required value="${escapeHtml(existingTicket?.title || '')}" placeholder="Brief summary of the issue">
                            </div>
                            <div class="row g-3 mb-3">
                                <div class="col-md-6">
                                    <label class="form-label fw-medium small">Category <span class="text-danger">*</span></label>
                                    <select id="tmCategory" class="form-select" required>
                                        <option value="">Select category...</option>
                                        ${activeCategories.map((c) => `
                                            <option value="${c.id}" ${existingTicket?.categoryId === c.id ? 'selected' : ''}>${escapeHtml(c.name)}</option>
                                        `).join('')}
                                    </select>
                                </div>
                                <div class="col-md-6">
                                    <label class="form-label fw-medium small">Priority</label>
                                    <select id="tmPriority" class="form-select" ${canChoosePriority ? '' : 'disabled'}>
                                        ${['Low', 'Normal', 'High', 'Urgent'].map((p) => `
                                            <option value="${p}" ${(existingTicket?.priorityName || 'Normal') === p ? 'selected' : ''}>${p}</option>
                                        `).join('')}
                                    </select>
                                </div>
                            </div>
                            ${canAssignOnCreate ? `
                                <div class="mb-3">
                                    <label class="form-label fw-medium small">Assign Agent (Optional)</label>
                                    <select id="tmAssignee" class="form-select">
                                        <option value="">Unassigned</option>
                                        ${cachedAgents.map((a) => `
                                            <option value="${a.id}">${escapeHtml(a.fullName)} (${escapeHtml(a.role)})</option>
                                        `).join('')}
                                    </select>
                                </div>
                            ` : ''}
                            <div class="mb-1">
                                <label class="form-label fw-medium small">Description <span class="text-danger">*</span></label>
                                <textarea id="tmDescription" class="form-control" rows="5" required placeholder="Describe the issue, steps to reproduce, or requested assistance...">${escapeHtml(existingTicket?.description || '')}</textarea>
                            </div>
                        </div>
                        <div class="modal-footer bg-light">
                            <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button>
                            <button type="submit" id="tmSubmitBtn" class="btn btn-primary px-4">
                                ${isEdit ? 'Save Changes' : 'Create Ticket'}
                            </button>
                        </div>
                    </form>
                </div>
            </div>
        </div>
    `;

    const modalEl = document.getElementById('ticketFormModal');
    const modal = new bootstrap.Modal(modalEl);
    modal.show();

    document.getElementById('ticketModalForm').addEventListener('submit', async (e) => {
        e.preventDefault();
        const errBox = document.getElementById('ticketModalError');
        const submitBtn = document.getElementById('tmSubmitBtn');
        errBox.classList.add('d-none');

        const payload = {
            title: document.getElementById('tmTitle').value.trim(),
            description: document.getElementById('tmDescription').value.trim(),
            categoryId: Number(document.getElementById('tmCategory').value),
            priority: document.getElementById('tmPriority').value
        };

        if (canAssignOnCreate) {
            const assigneeVal = document.getElementById('tmAssignee').value;
            payload.assignedUserId = assigneeVal ? Number(assigneeVal) : null;
        }

        if (!payload.title || !payload.description || !payload.categoryId) {
            errBox.textContent = 'Please complete all required fields.';
            errBox.classList.remove('d-none');
            return;
        }

        submitBtn.disabled = true;
        try {
            if (isEdit) {
                await apiRequest(`/tickets/${existingTicket.id}`, { method: 'PUT', body: payload });
                showToast('Ticket updated successfully.');
            } else {
                const created = await apiRequest('/tickets', { method: 'POST', body: payload });
                showToast(`Ticket ${created.ticketCode} created.`);
            }
            modal.hide();
            if (typeof onSaved === 'function') onSaved();
        } catch (error) {
            errBox.textContent = error.message || 'Unable to save ticket.';
            errBox.classList.remove('d-none');
        } finally {
            submitBtn.disabled = false;
        }
    });
}
