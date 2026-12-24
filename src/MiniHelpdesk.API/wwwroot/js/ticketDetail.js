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

let activePasteHandler = null;

function detachPasteHandler() {
    if (activePasteHandler) {
        window.removeEventListener('paste', activePasteHandler);
        activePasteHandler = null;
    }
}

export async function renderTicketDetail(container, ticketId) {
    detachPasteHandler();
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

        const imageAttachments = (attachments || []).filter((a) => a.isImage);
        const fileAttachments = (attachments || []).filter((a) => !a.isImage);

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
                <!-- Left column: Description + Image Gallery + Documents + Comments -->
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

                    <!-- Visual Screenshots & Image Gallery -->
                    <div class="mh-card p-4 mb-3">
                        <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
                            <h4 class="h6 fw-bold mb-0">
                                <i class="bi bi-images me-2 text-primary"></i>Screenshots &amp; Images (${imageAttachments.length})
                            </h4>
                            <div class="d-flex align-items-center gap-2">
                                ${imageAttachments.length > 2 ? `
                                    <div class="btn-group btn-group-sm" role="group" aria-label="Scroll gallery">
                                        <button type="button" id="btnGalleryScrollLeft" class="btn btn-outline-secondary" title="Scroll left">
                                            <i class="bi bi-chevron-left"></i>
                                        </button>
                                        <button type="button" id="btnGalleryScrollRight" class="btn btn-outline-secondary" title="Scroll right">
                                            <i class="bi bi-chevron-right"></i>
                                        </button>
                                    </div>
                                ` : ''}
                                <button type="button" id="btnAddImagesTrigger" class="btn btn-primary btn-sm">
                                    <i class="bi bi-plus-lg me-1"></i>Add Images
                                </button>
                            </div>
                        </div>

                        <div id="detailImageDropzone" class="image-dropzone p-3 text-center mb-3">
                            <input type="file" id="multiImageInput" class="d-none" accept="image/png,image/jpeg,image/gif,image/webp" multiple>
                            <div id="imageDropzoneLabel" class="small text-muted">
                                <i class="bi bi-cloud-arrow-up text-primary me-1"></i>
                                Click, drag &amp; drop multiple images, or press <kbd>Ctrl+V</kbd> to paste screenshots (PNG, JPG, GIF, WEBP &bull; up to 10 images)
                            </div>
                        </div>

                        ${imageAttachments.length === 0
                            ? '<div class="small text-muted text-center py-2">No screenshots attached yet. Add one or more images to illustrate the issue visually.</div>'
                            : `
                                <div id="imageGalleryGrid" class="gallery-scroll-strip">
                                    ${imageAttachments.map((img, idx) => {
                                        const canDelete = user.role === 'Admin' || img.uploadedByUserId === user.id;
                                        const previewUrl = `/api/v1/tickets/${ticket.id}/attachments/${img.id}/preview`;
                                        return `
                                            <div class="gallery-scroll-item">
                                                <div class="gallery-thumb-card h-100">
                                                    <div class="gallery-thumb-img-wrap btn-open-lightbox" data-index="${idx}" title="Click to view full size">
                                                        <img src="${previewUrl}" alt="${escapeHtml(img.originalFileName)}" class="gallery-thumb-img" loading="lazy">
                                                    </div>
                                                    ${canDelete ? `
                                                        <button type="button" class="btn btn-danger btn-sm gallery-delete-btn btn-delete-att" data-id="${img.id}" title="Delete image">
                                                            <i class="bi bi-trash"></i>
                                                        </button>
                                                    ` : ''}
                                                    <div class="p-2">
                                                        <div class="small fw-medium text-truncate" title="${escapeHtml(img.originalFileName)}">${escapeHtml(img.originalFileName)}</div>
                                                        <div class="text-muted d-flex justify-content-between align-items-center" style="font-size:0.72rem;">
                                                            <span>${escapeHtml(formatFileSize(img.fileSizeBytes))}</span>
                                                            <span class="text-success"><i class="bi bi-shield-check"></i> Clean</span>
                                                        </div>
                                                    </div>
                                                </div>
                                            </div>
                                        `;
                                    }).join('')}
                                </div>
                            `}
                    </div>

                    <!-- Other Attachments (Documents / Logs / Archives) -->
                    <div class="mh-card p-4 mb-3">
                        <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
                            <h4 class="h6 fw-bold mb-0">
                                <i class="bi bi-paperclip me-2 text-primary"></i>Files &amp; Documents (${fileAttachments.length})
                            </h4>
                            <span class="text-muted" style="font-size:0.75rem;">Max 10 MB &bull; MIME/signature &amp; virus-scan validated</span>
                        </div>

                        <div id="attachmentsList" class="d-flex flex-column gap-2 mb-3">
                            ${fileAttachments.length === 0
                                ? '<div class="small text-muted py-1">No non-image files attached.</div>'
                                : fileAttachments.map((a) => {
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

                    <!-- Comments & Threaded Replies -->
                    <div class="mh-card p-4">
                        <h4 class="h6 fw-bold mb-3">
                            <i class="bi bi-chat-left-text me-2 text-primary"></i>Comments (${comments.length})
                        </h4>

                        <div id="commentsList" class="d-flex flex-column gap-3 mb-4">
                            ${renderThreadedComments(comments)}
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

        // Multi-image upload helper (batch endpoint)
        const uploadImagesBatch = async (files) => {
            const list = Array.from(files || []);
            if (list.length === 0) return;

            const dropLabel = document.getElementById('imageDropzoneLabel');
            const triggerBtn = document.getElementById('btnAddImagesTrigger');
            if (dropLabel) dropLabel.textContent = `Uploading ${list.length} image(s)...`;
            if (triggerBtn) triggerBtn.disabled = true;

            const formData = new FormData();
            list.forEach((f) => formData.append('files', f));

            try {
                const uploaded = await apiUploadFile(`/tickets/${ticket.id}/attachments/batch`, formData);
                showToast(`${uploaded.length} image(s) uploaded and verified.`);
                renderTicketDetail(container, ticketId);
            } catch (error) {
                showToast(error.message || 'Image upload rejected.', 'danger');
                if (dropLabel) {
                    dropLabel.innerHTML = '<i class="bi bi-cloud-arrow-up text-primary me-1"></i>Click, drag &amp; drop multiple images, or press <kbd>Ctrl+V</kbd> to paste screenshots (PNG, JPG, GIF, WEBP &bull; up to 10 images)';
                }
                if (triggerBtn) triggerBtn.disabled = false;
            }
        };

        const multiInput = document.getElementById('multiImageInput');
        const dropzone = document.getElementById('detailImageDropzone');

        document.getElementById('btnAddImagesTrigger').addEventListener('click', () => multiInput.click());
        dropzone.addEventListener('click', () => multiInput.click());
        multiInput.addEventListener('change', () => {
            uploadImagesBatch(multiInput.files);
            multiInput.value = '';
        });

        dropzone.addEventListener('dragover', (e) => {
            e.preventDefault();
            dropzone.classList.add('drag-over');
        });
        dropzone.addEventListener('dragleave', () => dropzone.classList.remove('drag-over'));
        dropzone.addEventListener('drop', (e) => {
            e.preventDefault();
            dropzone.classList.remove('drag-over');
            uploadImagesBatch(e.dataTransfer?.files);
        });

        // Clipboard screenshot paste (Ctrl+V) while viewing this ticket
        activePasteHandler = (e) => {
            if (!window.location.hash.startsWith(`#/tickets/${ticket.id}`)) {
                detachPasteHandler();
                return;
            }
            const items = Array.from(e.clipboardData?.items || []);
            const pastedImages = items
                .filter((it) => it.kind === 'file' && it.type.startsWith('image/'))
                .map((it, idx) => {
                    const file = it.getAsFile();
                    if (!file) return null;
                    const ext = file.type === 'image/jpeg' ? '.jpg' : file.type === 'image/gif' ? '.gif' : file.type === 'image/webp' ? '.webp' : '.png';
                    const name = file.name && file.name !== 'image.png' ? file.name : `screenshot-${Date.now()}-${idx + 1}${ext}`;
                    return new File([file], name, { type: file.type });
                })
                .filter(Boolean);

            if (pastedImages.length > 0) {
                e.preventDefault();
                uploadImagesBatch(pastedImages);
            }
        };
        window.addEventListener('paste', activePasteHandler);

        // Lightbox trigger on gallery thumbnails + horizontal scroll arrows
        const galleryStrip = document.getElementById('imageGalleryGrid');
        const scrollLeftBtn = document.getElementById('btnGalleryScrollLeft');
        const scrollRightBtn = document.getElementById('btnGalleryScrollRight');
        if (galleryStrip && scrollLeftBtn && scrollRightBtn) {
            scrollLeftBtn.addEventListener('click', () => {
                galleryStrip.scrollBy({ left: -260, behavior: 'smooth' });
            });
            scrollRightBtn.addEventListener('click', () => {
                galleryStrip.scrollBy({ left: 260, behavior: 'smooth' });
            });
        }

        container.querySelectorAll('.btn-open-lightbox').forEach((el) => {
            el.addEventListener('click', () => {
                openImageLightbox(ticket.id, imageAttachments, Number(el.dataset.index), user, () => {
                    renderTicketDetail(container, ticketId);
                });
            });
        });

        // Single document/file upload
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
            btn.addEventListener('click', async (ev) => {
                ev.stopPropagation();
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

        // Inline Reply Comment composer handlers
        container.querySelectorAll('.btn-reply-comment').forEach((btn) => {
            btn.addEventListener('click', () => {
                const parentId = Number(btn.dataset.commentId);
                const parentAuthor = btn.dataset.author || 'User';

                // Close any existing inline reply box
                container.querySelectorAll('.inline-reply-box').forEach((box) => box.remove());

                const slot = container.querySelector(`.reply-composer-slot[data-slot-id="${parentId}"]`);
                if (!slot) return;

                slot.innerHTML = `
                    <form class="inline-reply-box" data-parent-id="${parentId}">
                        <div class="d-flex align-items-center justify-content-between mb-2">
                            <span class="small fw-semibold text-primary">
                                <i class="bi bi-reply-fill me-1"></i>Replying to ${escapeHtml(parentAuthor)}
                            </span>
                            <button type="button" class="btn-close btn-sm btn-cancel-reply" aria-label="Cancel reply"></button>
                        </div>
                        <textarea class="form-control form-control-sm mb-2 reply-textarea" rows="2" maxlength="2000" required placeholder="Write a reply... (Ctrl+Enter to send)"></textarea>
                        <div class="d-flex justify-content-end gap-2">
                            <button type="button" class="btn btn-outline-secondary btn-sm btn-cancel-reply">Cancel</button>
                            <button type="submit" class="btn btn-primary btn-sm px-3 btn-send-reply">
                                <i class="bi bi-send me-1"></i>Send Reply
                            </button>
                        </div>
                    </form>
                `;

                const form = slot.querySelector('.inline-reply-box');
                const textarea = form.querySelector('.reply-textarea');
                textarea.focus();

                form.querySelectorAll('.btn-cancel-reply').forEach((cancelBtn) => {
                    cancelBtn.addEventListener('click', () => {
                        slot.innerHTML = '';
                    });
                });

                textarea.addEventListener('keydown', (ev) => {
                    if ((ev.ctrlKey || ev.metaKey) && ev.key === 'Enter') {
                        ev.preventDefault();
                        form.requestSubmit();
                    }
                });

                form.addEventListener('submit', async (ev) => {
                    ev.preventDefault();
                    const replyText = textarea.value.trim();
                    if (!replyText) return;

                    const sendBtn = form.querySelector('.btn-send-reply');
                    sendBtn.disabled = true;
                    try {
                        await apiRequest(`/tickets/${ticket.id}/comments`, {
                            method: 'POST',
                            body: { content: replyText, parentCommentId: parentId }
                        });
                        showToast('Reply posted.');
                        renderTicketDetail(container, ticketId);
                    } catch (error) {
                        showToast(error.message || 'Failed to post reply.', 'danger');
                        sendBtn.disabled = false;
                    }
                });
            });
        });
    } catch (error) {
        container.innerHTML = `
            <div class="mb-3"><a href="#/tickets" class="text-decoration-none small"><i class="bi bi-arrow-left me-1"></i>Back to Tickets</a></div>
            ${renderError(error.message || 'Failed to load ticket.')}
        `;
    }
}

function openImageLightbox(ticketId, images, startIndex, currentUser, onChanged) {
    if (!images || images.length === 0) return;

    let currentIdx = Math.max(0, Math.min(startIndex, images.length - 1));
    const modalHost = document.getElementById('modalHost');

    modalHost.innerHTML = `
        <div class="modal fade" id="imageLightboxModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-xl modal-dialog-centered">
                <div class="modal-content border-0 shadow-lg overflow-hidden">
                    <div class="modal-header py-2 px-3 bg-dark text-white border-secondary">
                        <div class="d-flex align-items-center gap-2 min-w-0">
                            <span id="lbCounter" class="badge text-bg-primary"></span>
                            <span id="lbTitle" class="small fw-semibold text-truncate"></span>
                        </div>
                        <button type="button" class="btn-close btn-close-white" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <div class="lightbox-stage">
                        <button type="button" id="lbPrevBtn" class="btn btn-dark bg-opacity-75 position-absolute start-0 ms-2 rounded-circle" aria-label="Previous image">
                            <i class="bi bi-chevron-left"></i>
                        </button>
                        <img id="lbImage" src="" alt="" class="lightbox-img">
                        <button type="button" id="lbNextBtn" class="btn btn-dark bg-opacity-75 position-absolute end-0 me-2 rounded-circle" aria-label="Next image">
                            <i class="bi bi-chevron-right"></i>
                        </button>
                    </div>
                    <div class="modal-footer py-2 px-3 bg-light d-flex justify-content-between align-items-center">
                        <div id="lbMeta" class="small text-muted"></div>
                        <div class="d-flex gap-2">
                            <button type="button" id="lbDownloadBtn" class="btn btn-sm btn-outline-primary">
                                <i class="bi bi-download me-1"></i>Download
                            </button>
                            <button type="button" id="lbDeleteBtn" class="btn btn-sm btn-outline-danger d-none">
                                <i class="bi bi-trash me-1"></i>Delete
                            </button>
                        </div>
                    </div>
                </div>
            </div>
        </div>
    `;

    const modalEl = document.getElementById('imageLightboxModal');
    const modal = new bootstrap.Modal(modalEl);

    const renderSlide = () => {
        const img = images[currentIdx];
        document.getElementById('lbCounter').textContent = `${currentIdx + 1} / ${images.length}`;
        document.getElementById('lbTitle').textContent = img.originalFileName;
        const imgEl = document.getElementById('lbImage');
        imgEl.src = `/api/v1/tickets/${ticketId}/attachments/${img.id}/preview`;
        imgEl.alt = img.originalFileName;
        document.getElementById('lbMeta').textContent =
            `${formatFileSize(img.fileSizeBytes)} • Uploaded by ${img.uploadedByName} on ${formatDateTime(img.createdAt)} • ${img.virusScanStatus}`;

        document.getElementById('lbPrevBtn').classList.toggle('d-none', images.length <= 1);
        document.getElementById('lbNextBtn').classList.toggle('d-none', images.length <= 1);

        const canDelete = currentUser.role === 'Admin' || img.uploadedByUserId === currentUser.id;
        document.getElementById('lbDeleteBtn').classList.toggle('d-none', !canDelete);
    };

    const goPrev = () => {
        currentIdx = (currentIdx - 1 + images.length) % images.length;
        renderSlide();
    };

    const goNext = () => {
        currentIdx = (currentIdx + 1) % images.length;
        renderSlide();
    };

    document.getElementById('lbPrevBtn').addEventListener('click', goPrev);
    document.getElementById('lbNextBtn').addEventListener('click', goNext);

    document.getElementById('lbDownloadBtn').addEventListener('click', async () => {
        const img = images[currentIdx];
        try {
            await apiDownloadFile(`/tickets/${ticketId}/attachments/${img.id}/download`, img.originalFileName);
        } catch (err) {
            showToast(err.message || 'Download failed.', 'danger');
        }
    });

    document.getElementById('lbDeleteBtn').addEventListener('click', async () => {
        const img = images[currentIdx];
        try {
            await apiRequest(`/tickets/${ticketId}/attachments/${img.id}`, { method: 'DELETE' });
            showToast('Image deleted.', 'info');
            modal.hide();
            onChanged();
        } catch (err) {
            showToast(err.message || 'Delete failed.', 'danger');
        }
    });

    const keyHandler = (ev) => {
        if (images.length <= 1) return;
        if (ev.key === 'ArrowLeft') goPrev();
        else if (ev.key === 'ArrowRight') goNext();
    };
    window.addEventListener('keydown', keyHandler);
    modalEl.addEventListener('hidden.bs.modal', () => window.removeEventListener('keydown', keyHandler));

    renderSlide();
    modal.show();
}

function renderThreadedComments(comments) {
    if (!comments || comments.length === 0) {
        return renderEmpty('No comments yet', 'Add an update or reply below.');
    }

    const byId = new Map(comments.map((c) => [c.id, c]));
    const rootThreads = [];
    const repliesByRootId = new Map();

    const findRootId = (comment) => {
        let current = comment;
        const visited = new Set([current.id]);
        while (current.parentCommentId && byId.has(current.parentCommentId) && !visited.has(current.parentCommentId)) {
            current = byId.get(current.parentCommentId);
            visited.add(current.id);
        }
        return current.id;
    };

    for (const c of comments) {
        if (!c.parentCommentId || !byId.has(c.parentCommentId)) {
            rootThreads.push(c);
        } else {
            const rootId = findRootId(c);
            if (!repliesByRootId.has(rootId)) {
                repliesByRootId.set(rootId, []);
            }
            repliesByRootId.get(rootId).push(c);
        }
    }

    const renderCommentCard = (c, isReply) => `
        <div class="p-3 rounded-3 border ${isReply ? 'bg-white' : 'bg-light bg-opacity-50'}" data-comment-card-id="${c.id}">
            <div class="d-flex align-items-center justify-content-between flex-wrap gap-2 mb-2">
                <div class="d-flex align-items-center gap-2 flex-wrap">
                    <strong class="small">${escapeHtml(c.userFullName)}</strong>
                    ${roleBadge(c.userRole)}
                    ${c.parentUserFullName ? `<span class="text-muted" style="font-size:0.75rem;"><i class="bi bi-reply-fill text-primary me-1"></i>replied to <strong>${escapeHtml(c.parentUserFullName)}</strong></span>` : ''}
                </div>
                <div class="d-flex align-items-center gap-2">
                    <span class="text-muted" style="font-size:0.76rem;">${escapeHtml(formatDateTime(c.createdAt))}</span>
                    <button type="button" class="btn btn-link btn-sm p-0 text-decoration-none small btn-reply-comment" data-comment-id="${c.id}" data-author="${escapeHtml(c.userFullName)}">
                        <i class="bi bi-reply me-1"></i>Reply
                    </button>
                </div>
            </div>
            ${c.parentContentPreview ? `
                <div class="comment-reply-quote mb-2">
                    <span class="fw-semibold">${escapeHtml(c.parentUserFullName || 'Comment')}:</span> ${escapeHtml(c.parentContentPreview)}
                </div>
            ` : ''}
            <div class="description-box small text-dark">${escapeHtml(c.content)}</div>
            <div class="reply-composer-slot" data-slot-id="${c.id}"></div>
        </div>
    `;

    return rootThreads.map((root) => {
        const replies = repliesByRootId.get(root.id) || [];
        return `
            <div class="comment-thread-group">
                ${renderCommentCard(root, false)}
                ${replies.length > 0 ? `
                    <div class="comment-replies-thread">
                        ${replies.map((r) => renderCommentCard(r, true)).join('')}
                    </div>
                ` : ''}
            </div>
        `;
    }).join('');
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
