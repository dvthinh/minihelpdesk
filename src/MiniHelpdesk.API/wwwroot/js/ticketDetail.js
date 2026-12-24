import { apiDownloadFile, apiRequest, apiUploadFile } from './api.js';
import { getCurrentUser } from './auth.js';
import { openTicketFormModal } from './tickets.js';
import {
    escapeHtml,
    formatDateTime,
    formatFileSize,
    priorityBadge,
    renderEmpty,
    renderError,
    renderLoading,
    roleBadge,
    showToast,
    slaBadge,
    statusBadge
} from './utils.js';

export async function renderTicketDetail(container, ticketId) {
    container.innerHTML = renderLoading('Loading ticket details...');
    const user = getCurrentUser();

    try {
        const requests = [
            apiRequest(`/tickets/${ticketId}`),
            apiRequest(`/tickets/${ticketId}/comments`),
            apiRequest(`/tickets/${ticketId}/history`),
            apiRequest(`/tickets/${ticketId}/attachments`)
        ];
        if (user.role === 'Admin') {
            requests.push(apiRequest('/users?isActive=true'));
        }

        const [ticket, comments, history, attachments, users] = await Promise.all(requests);
        const assignableAgents = (users || []).filter((u) => u.role === 'Admin' || u.role === 'Agent');

        const canEdit = user.role === 'Admin' ||
            (user.role === 'Agent' && ticket.statusName !== 'Closed') ||
            (user.role === 'Requester' && ticket.createdByUserId === user.id && ticket.statusName === 'Open');

        const canUpdateStatus = user.role === 'Admin' || (user.role === 'Agent' && ticket.statusName !== 'Closed');
        const canUpdatePriority = user.role === 'Admin' || user.role === 'Agent';
        const canAssign = user.role === 'Admin';

        const statusOptions = getAllowedStatuses(ticket.statusName, user.role);

        container.innerHTML = `
            <div class="mb-3 d-flex flex-wrap align-items-center justify-content-between gap-2">
                <div>
                    <a href="#/tickets" class="text-decoration-none small fw-medium">
                        <i class="bi bi-arrow-left me-1"></i>Back to Tickets
                    </a>
                    <div class="d-flex align-items-center flex-wrap gap-2 mt-1">
                        <span class="badge text-bg-dark font-monospace fs-6">${escapeHtml(ticket.ticketCode)}</span>
                        <h3 class="h5 fw-bold mb-0">${escapeHtml(ticket.title)}</h3>
                    </div>
                </div>
                ${canEdit ? `
                    <button type="button" id="btnEditCurrentTicket" class="btn btn-outline-primary btn-sm">
                        <i class="bi bi-pencil me-1"></i>Edit Ticket
                    </button>
                ` : ''}
            </div>

            <div class="row g-3">
                <!-- Left column: Description + Attachments + Comments -->
                <div class="col-12 col-lg-8">
                    <div class="mh-card p-4 mb-3">
                        <div class="d-flex flex-wrap gap-2 mb-3">
                            ${statusBadge(ticket.statusName)}
                            ${priorityBadge(ticket.priorityName)}
                            ${slaBadge(ticket.slaStatus)}
                            <span class="badge rounded-pill text-bg-light border text-dark">
                                <i class="bi bi-tag me-1"></i>${escapeHtml(ticket.categoryName)}
                            </span>
                        </div>
                        <h4 class="h6 fw-semibold text-uppercase text-muted mb-2" style="font-size:0.75rem;letter-spacing:0.05em;">Description</h4>
                        <div id="ticketDescriptionContent" class="description-box text-dark bg-light p-3 rounded-3 border"></div>
                    </div>

                    <!-- Attachments -->
                    <div class="mh-card p-4 mb-3">
                        <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
                            <h4 class="h6 fw-bold mb-0">
                                <i class="bi bi-paperclip me-2 text-primary"></i>Attachments (${attachments.length})
                            </h4>
                            <span class="text-muted" style="font-size:0.75rem;">Max 10 MB &bull; MIME/signature &amp; virus-scan validated</span>
                        </div>

                        <div id="attachmentsList" class="d-flex flex-column gap-2 mb-3">
                            ${attachments.length === 0
                                ? '<div class="small text-muted py-2">No files attached yet.</div>'
                                : attachments.map((a) => {
                                    const canDelete = user.role === 'Admin' || a.uploadedByUserId === user.id;
                                    return `
                                        <div class="d-flex align-items-center justify-content-between flex-wrap gap-2 p-2 px-3 rounded-3 border bg-light bg-opacity-50">
                                            <div class="min-w-0">
                                                <div class="fw-medium small text-truncate">
                                                    <i class="bi bi-file-earmark-text me-1 text-primary"></i>${escapeHtml(a.originalFileName)}
                                                </div>
                                                <div class="text-muted" style="font-size:0.74rem;">
                                                    ${escapeHtml(formatFileSize(a.fileSizeBytes))} &bull;
                                                    ${escapeHtml(a.uploadedByName)} &bull;
                                                    ${escapeHtml(formatDateTime(a.createdAt))} &bull;
                                                    <span class="text-success"><i class="bi bi-shield-check"></i> ${escapeHtml(a.virusScanStatus)}</span>
                                                </div>
                                            </div>
                                            <div class="d-flex gap-1">
                                                <button type="button" class="btn btn-sm btn-outline-primary btn-download-att" data-id="${a.id}" data-name="${escapeHtml(a.originalFileName)}" title="Download">
                                                    <i class="bi bi-download"></i>
                                                </button>
                                                ${canDelete ? `
                                                    <button type="button" class="btn btn-sm btn-outline-danger btn-delete-att" data-id="${a.id}" title="Delete">
                                                        <i class="bi bi-trash"></i>
                                                    </button>
                                                ` : ''}
                                            </div>
                                        </div>
                                    `;
                                }).join('')}
                        </div>

                        <form id="uploadAttachmentForm" class="d-flex flex-wrap gap-2 align-items-center">
                            <input type="file" id="attachmentFileInput" class="form-control form-control-sm" style="max-width: 360px;" required>
                            <button type="submit" id="btnUploadAttachment" class="btn btn-outline-primary btn-sm px-3">
                                <i class="bi bi-upload me-1"></i>Upload File
                            </button>
                        </form>
                    </div>

                    <!-- Comments -->
                    <div class="mh-card p-4">
                        <h4 class="h6 fw-bold mb-3">
                            <i class="bi bi-chat-left-text me-2 text-primary"></i>Comments (${comments.length})
                        </h4>

                        <div id="commentsList" class="d-flex flex-column gap-3 mb-4">
                            ${comments.length === 0
                                ? renderEmpty('No comments yet', 'Add an update or reply below.')
                                : comments.map((c) => `
                                    <div class="p-3 rounded-3 border bg-light bg-opacity-50">
                                        <div class="d-flex align-items-center justify-content-between flex-wrap gap-2 mb-2">
                                            <div class="d-flex align-items-center gap-2">
                                                <strong class="small">${escapeHtml(c.userFullName)}</strong>
                                                ${roleBadge(c.userRole)}
                                            </div>
                                            <span class="text-muted" style="font-size:0.76rem;">${escapeHtml(formatDateTime(c.createdAt))}</span>
                                        </div>
                                        <div class="description-box small text-dark">${escapeHtml(c.content)}</div>
                                    </div>
                                `).join('')}
                        </div>

                        <form id="addCommentForm">
                            <div class="mb-2">
                                <label for="commentContentInput" class="form-label small fw-medium">Add a Comment</label>
                                <textarea id="commentContentInput" class="form-control" rows="3" maxlength="2000" required placeholder="Write a response or internal update..."></textarea>
                            </div>
                            <div class="d-flex justify-content-end">
                                <button type="submit" id="btnSubmitComment" class="btn btn-primary btn-sm px-3">
                                    <i class="bi bi-send me-1"></i>Post Comment
                                </button>
                            </div>
                        </form>
                    </div>
                </div>

                <!-- Right column: Metadata, SLA, Workflow Actions, Audit History -->
                <div class="col-12 col-lg-4">
                    <div class="mh-card p-3 mb-3">
                        <h4 class="h6 fw-bold mb-3">Ticket &amp; SLA Details</h4>
                        <dl class="row small mb-0">
                            <dt class="col-5 text-muted fw-medium">Requester</dt>
                            <dd class="col-7">${escapeHtml(ticket.createdByName)}</dd>

                            <dt class="col-5 text-muted fw-medium">Assigned Agent</dt>
                            <dd class="col-7">${escapeHtml(ticket.assignedUserName || 'Unassigned')}</dd>

                            <dt class="col-5 text-muted fw-medium">SLA Target</dt>
                            <dd class="col-7">${escapeHtml(formatDateTime(ticket.slaDueAt))}</dd>

                            ${ticket.slaEscalatedAt ? `
                                <dt class="col-5 text-danger fw-medium">Escalated At</dt>
                                <dd class="col-7 text-danger">${escapeHtml(formatDateTime(ticket.slaEscalatedAt))}</dd>
                            ` : ''}

                            <dt class="col-5 text-muted fw-medium">Created</dt>
                            <dd class="col-7">${escapeHtml(formatDateTime(ticket.createdAt))}</dd>

                            <dt class="col-5 text-muted fw-medium mb-0">Last Updated</dt>
                            <dd class="col-7 mb-0">${escapeHtml(formatDateTime(ticket.updatedAt))}</dd>
                        </dl>
                    </div>

                    ${(canUpdateStatus || canUpdatePriority || canAssign) ? `
                        <div class="mh-card p-3 mb-3">
                            <h4 class="h6 fw-bold mb-3">Workflow Actions</h4>

                            ${canUpdateStatus ? `
                                <div class="mb-3">
                                    <label class="form-label small fw-medium text-muted mb-1">Change Status</label>
                                    <div class="input-group input-group-sm">
                                        <select id="detailStatusSelect" class="form-select">
                                            <option value="${escapeHtml(ticket.statusName)}" selected>${ticket.statusName === 'InProgress' ? 'In Progress' : escapeHtml(ticket.statusName)} (Current)</option>
                                            ${statusOptions.map((s) => `<option value="${s}">${s === 'InProgress' ? 'In Progress' : s}</option>`).join('')}
                                        </select>
                                        <button type="button" id="btnUpdateStatus" class="btn btn-primary">Update</button>
                                    </div>
                                </div>
                            ` : ''}

                            ${canUpdatePriority ? `
                                <div class="mb-3">
                                    <label class="form-label small fw-medium text-muted mb-1">Change Priority</label>
                                    <div class="input-group input-group-sm">
                                        <select id="detailPrioritySelect" class="form-select">
                                            ${['Low', 'Normal', 'High', 'Urgent'].map((p) => `
                                                <option value="${p}" ${ticket.priorityName === p ? 'selected' : ''}>${p}</option>
                                            `).join('')}
                                        </select>
                                        <button type="button" id="btnUpdatePriority" class="btn btn-outline-primary">Update</button>
                                    </div>
                                </div>
                            ` : ''}

                            ${canAssign ? `
                                <div>
                                    <label class="form-label small fw-medium text-muted mb-1">Assign Agent</label>
                                    <div class="input-group input-group-sm">
                                        <select id="detailAssignSelect" class="form-select">
                                            <option value="">Unassigned</option>
                                            ${assignableAgents.map((a) => `
                                                <option value="${a.id}" ${ticket.assignedUserId === a.id ? 'selected' : ''}>${escapeHtml(a.fullName)} (${escapeHtml(a.role)})</option>
                                            `).join('')}
                                        </select>
                                        <button type="button" id="btnAssignAgent" class="btn btn-outline-primary">Assign</button>
                                    </div>
                                </div>
                            ` : ''}
                        </div>
                    ` : ''}

                    <!-- Audit History -->
                    <div class="mh-card p-3">
                        <h4 class="h6 fw-bold mb-3">
                            <i class="bi bi-clock-history me-1 text-primary"></i>Audit History
                        </h4>
                        ${history.length === 0
                            ? '<div class="small text-muted">No history entries recorded.</div>'
                            : `
                                <div class="history-timeline">
                                    ${history.map((h) => `
                                        <div class="history-item">
                                            <div class="d-flex justify-content-between align-items-baseline gap-2">
                                                <span class="badge text-bg-light border text-dark">${escapeHtml(h.action)}</span>
                                                <span class="text-muted" style="font-size:0.72rem;">${escapeHtml(formatDateTime(h.createdAt))}</span>
                                            </div>
                                            <div class="small mt-1">
                                                ${h.oldValue ? `<span class="text-muted">${escapeHtml(h.oldValue)}</span> <i class="bi bi-arrow-right mx-1 text-muted"></i> ` : ''}
                                                <span class="fw-medium">${escapeHtml(h.newValue || '')}</span>
                                            </div>
                                            <div class="text-muted" style="font-size:0.74rem;">by ${escapeHtml(h.userFullName)}</div>
                                        </div>
                                    `).join('')}
                                </div>
                            `}
                    </div>
                </div>
            </div>
        `;

        document.getElementById('ticketDescriptionContent').textContent = ticket.description;

        // Attachment upload/download/delete
        document.getElementById('uploadAttachmentForm').addEventListener('submit', async (e) => {
            e.preventDefault();
            const fileInput = document.getElementById('attachmentFileInput');
            const btn = document.getElementById('btnUploadAttachment');
            if (!fileInput.files || fileInput.files.length === 0) return;

            const formData = new FormData();
            formData.append('file', fileInput.files[0]);

            btn.disabled = true;
            try {
                await apiUploadFile(`/tickets/${ticket.id}/attachments`, formData);
                showToast('Attachment uploaded and verified.');
                renderTicketDetail(container, ticketId);
            } catch (error) {
                showToast(error.message || 'Attachment upload rejected.', 'danger');
                btn.disabled = false;
            }
        });

        container.querySelectorAll('.btn-download-att').forEach((btn) => {
            btn.addEventListener('click', async () => {
                try {
                    await apiDownloadFile(`/tickets/${ticket.id}/attachments/${btn.dataset.id}/download`, btn.dataset.name);
                } catch (error) {
                    showToast(error.message || 'Download failed.', 'danger');
                }
            });
        });

        container.querySelectorAll('.btn-delete-att').forEach((btn) => {
            btn.addEventListener('click', async () => {
                btn.disabled = true;
                try {
                    await apiRequest(`/tickets/${ticket.id}/attachments/${btn.dataset.id}`, { method: 'DELETE' });
                    showToast('Attachment removed.', 'info');
                    renderTicketDetail(container, ticketId);
                } catch (error) {
                    showToast(error.message || 'Delete failed.', 'danger');
                    btn.disabled = false;
                }
            });
        });

        // Edit & workflow handlers
        const editBtn = document.getElementById('btnEditCurrentTicket');
        if (editBtn) {
            editBtn.addEventListener('click', () => {
                openTicketFormModal(ticket, () => renderTicketDetail(container, ticketId));
            });
        }

        const statusBtn = document.getElementById('btnUpdateStatus');
        if (statusBtn) {
            statusBtn.addEventListener('click', async () => {
                const newStatus = document.getElementById('detailStatusSelect').value;
                if (newStatus === ticket.statusName) {
                    showToast('Select a different status to transition.', 'info');
                    return;
                }
                statusBtn.disabled = true;
                try {
                    await apiRequest(`/tickets/${ticket.id}/status`, {
                        method: 'PATCH',
                        body: { status: newStatus }
                    });
                    showToast(`Status updated to ${newStatus}.`);
                    renderTicketDetail(container, ticketId);
                } catch (error) {
                    showToast(error.message || 'Could not update status.', 'danger');
                    statusBtn.disabled = false;
                }
            });
        }

        const priorityBtn = document.getElementById('btnUpdatePriority');
        if (priorityBtn) {
            priorityBtn.addEventListener('click', async () => {
                const newPriority = document.getElementById('detailPrioritySelect').value;
                priorityBtn.disabled = true;
                try {
                    await apiRequest(`/tickets/${ticket.id}/priority`, {
                        method: 'PATCH',
                        body: { priority: newPriority }
                    });
                    showToast(`Priority updated to ${newPriority} (SLA recalculated).`);
                    renderTicketDetail(container, ticketId);
                } catch (error) {
                    showToast(error.message || 'Could not update priority.', 'danger');
                    priorityBtn.disabled = false;
                }
            });
        }

        const assignBtn = document.getElementById('btnAssignAgent');
        if (assignBtn) {
            assignBtn.addEventListener('click', async () => {
                const val = document.getElementById('detailAssignSelect').value;
                assignBtn.disabled = true;
                try {
                    await apiRequest(`/tickets/${ticket.id}/assign`, {
                        method: 'PATCH',
                        body: { assignedUserId: val ? Number(val) : null }
                    });
                    showToast('Ticket assignment updated and agent notified.');
                    renderTicketDetail(container, ticketId);
                } catch (error) {
                    showToast(error.message || 'Could not assign ticket.', 'danger');
                    assignBtn.disabled = false;
                }
            });
        }

        document.getElementById('addCommentForm').addEventListener('submit', async (e) => {
            e.preventDefault();
            const textarea = document.getElementById('commentContentInput');
            const submitBtn = document.getElementById('btnSubmitComment');
            const content = textarea.value.trim();
            if (!content) return;

            submitBtn.disabled = true;
            try {
                await apiRequest(`/tickets/${ticket.id}/comments`, {
                    method: 'POST',
                    body: { content }
                });
                showToast('Comment posted.');
                renderTicketDetail(container, ticketId);
            } catch (error) {
                showToast(error.message || 'Failed to add comment.', 'danger');
                submitBtn.disabled = false;
            }
        });
    } catch (error) {
        container.innerHTML = `
            <div class="mb-3"><a href="#/tickets" class="text-decoration-none small"><i class="bi bi-arrow-left me-1"></i>Back to Tickets</a></div>
            ${renderError(error.message || 'Failed to load ticket.')}
        `;
    }
}

function getAllowedStatuses(currentStatus, role) {
    const map = {
        Open: ['InProgress', 'Resolved', 'Closed'],
        InProgress: ['Open', 'Resolved', 'Closed'],
        Resolved: ['InProgress', 'Closed'],
        Closed: role === 'Admin' ? ['Open'] : []
    };
    return map[currentStatus] || [];
}
