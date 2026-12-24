import { apiRequest, buildQueryString } from './api.js';
import { getCurrentUser } from './auth.js';
import {
    activeBadge,
    escapeHtml,
    formatDateShort,
    renderEmpty,
    renderError,
    renderLoading,
    roleBadge,
    showToast
} from './utils.js';

const userFilter = { role: '', isActive: '' };

export async function renderUsersPage(container) {
    container.innerHTML = renderLoading('Loading users...');
    const currentUser = getCurrentUser();

    try {
        const qs = buildQueryString(userFilter);
        const users = await apiRequest(`/users${qs}`);

        container.innerHTML = `
            <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
                <div>
                    <h3 class="h5 fw-bold mb-1">User Management</h3>
                    <p class="text-muted small mb-0">Manage accounts, roles, and access status</p>
                </div>
                <button type="button" id="btnNewUser" class="btn btn-primary">
                    <i class="bi bi-person-plus me-1"></i>New User
                </button>
            </div>

            <div class="mh-card p-3 mb-3">
                <div class="row g-2 align-items-end">
                    <div class="col-6 col-md-3">
                        <label class="form-label small text-muted mb-1">Role</label>
                        <select id="userRoleFilter" class="form-select form-select-sm">
                            <option value="">All Roles</option>
                            <option value="Admin" ${userFilter.role === 'Admin' ? 'selected' : ''}>Admin</option>
                            <option value="Agent" ${userFilter.role === 'Agent' ? 'selected' : ''}>Agent</option>
                            <option value="Requester" ${userFilter.role === 'Requester' ? 'selected' : ''}>Requester</option>
                        </select>
                    </div>
                    <div class="col-6 col-md-3">
                        <label class="form-label small text-muted mb-1">Status</label>
                        <select id="userActiveFilter" class="form-select form-select-sm">
                            <option value="">All Statuses</option>
                            <option value="true" ${userFilter.isActive === 'true' ? 'selected' : ''}>Active</option>
                            <option value="false" ${userFilter.isActive === 'false' ? 'selected' : ''}>Inactive</option>
                        </select>
                    </div>
                    <div class="col-auto">
                        <button type="button" id="btnApplyUserFilter" class="btn btn-primary btn-sm px-3">Filter</button>
                    </div>
                </div>
            </div>

            <div class="mh-card overflow-hidden">
                ${users.length === 0
                    ? renderEmpty('No users found', 'Try changing your filter criteria.')
                    : `
                        <div class="table-responsive">
                            <table class="table table-hover mb-0">
                                <thead>
                                    <tr>
                                        <th>Full Name</th>
                                        <th>Email</th>
                                        <th>Role</th>
                                        <th>Status</th>
                                        <th>Created</th>
                                        <th class="text-end">Actions</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    ${users.map((u) => {
                                        const isSelf = u.id === currentUser.id;
                                        return `
                                            <tr>
                                                <td class="fw-semibold">${escapeHtml(u.fullName)} ${isSelf ? '<span class="badge text-bg-light border text-muted ms-1">You</span>' : ''}</td>
                                                <td class="small text-muted">${escapeHtml(u.email)}</td>
                                                <td>${roleBadge(u.role)}</td>
                                                <td>${activeBadge(u.isActive)}</td>
                                                <td class="small text-muted">${escapeHtml(formatDateShort(u.createdAt))}</td>
                                                <td class="text-end text-nowrap">
                                                    <button type="button" class="btn btn-sm btn-outline-secondary me-1 btn-edit-user" data-id="${u.id}">
                                                        <i class="bi bi-pencil"></i> Edit
                                                    </button>
                                                    <button type="button" class="btn btn-sm btn-outline-info me-1 btn-revoke-user" data-id="${u.id}" title="Revoke active refresh sessions">
                                                        <i class="bi bi-shield-x"></i> Revoke
                                                    </button>
                                                    ${!isSelf ? `
                                                        <button type="button" class="btn btn-sm ${u.isActive ? 'btn-outline-warning' : 'btn-outline-success'} btn-toggle-user" data-id="${u.id}" data-active="${u.isActive}">
                                                            ${u.isActive ? 'Deactivate' : 'Activate'}
                                                        </button>
                                                    ` : ''}
                                                </td>
                                            </tr>
                                        `;
                                    }).join('')}
                                </tbody>
                            </table>
                        </div>
                    `}
            </div>
        `;

        document.getElementById('btnApplyUserFilter').addEventListener('click', () => {
            userFilter.role = document.getElementById('userRoleFilter').value;
            userFilter.isActive = document.getElementById('userActiveFilter').value;
            renderUsersPage(container);
        });

        document.getElementById('btnNewUser').addEventListener('click', () => {
            openUserModal(null, () => renderUsersPage(container));
        });

        container.querySelectorAll('.btn-edit-user').forEach((btn) => {
            btn.addEventListener('click', () => {
                const user = users.find((x) => String(x.id) === btn.dataset.id);
                if (user) openUserModal(user, () => renderUsersPage(container));
            });
        });

        container.querySelectorAll('.btn-revoke-user').forEach((btn) => {
            btn.addEventListener('click', async () => {
                btn.disabled = true;
                try {
                    await apiRequest(`/users/${btn.dataset.id}/revoke-sessions`, { method: 'POST' });
                    showToast('User refresh sessions revoked.');
                } catch (error) {
                    showToast(error.message || 'Failed to revoke sessions.', 'danger');
                } finally {
                    btn.disabled = false;
                }
            });
        });

        container.querySelectorAll('.btn-toggle-user').forEach((btn) => {
            btn.addEventListener('click', async () => {
                const id = btn.dataset.id;
                const nextActive = btn.dataset.active !== 'true';
                btn.disabled = true;
                try {
                    await apiRequest(`/users/${id}/active`, {
                        method: 'PATCH',
                        body: { isActive: nextActive }
                    });
                    showToast(`User ${nextActive ? 'activated' : 'deactivated'}.`);
                    renderUsersPage(container);
                } catch (error) {
                    showToast(error.message || 'Failed to update user status.', 'danger');
                    btn.disabled = false;
                }
            });
        });
    } catch (error) {
        container.innerHTML = renderError(error.message || 'Failed to load users.');
    }
}

function openUserModal(existing, onSaved) {
    const isEdit = Boolean(existing);
    const modalHost = document.getElementById('modalHost');
    modalHost.innerHTML = `
        <div class="modal fade" id="userModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-dialog-centered">
                <div class="modal-content border-0 shadow">
                    <div class="modal-header">
                        <h5 class="modal-title fw-bold">${isEdit ? 'Edit User' : 'Create User'}</h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <form id="userForm" novalidate>
                        <div class="modal-body">
                            <div id="userModalError" class="alert alert-danger d-none py-2 small"></div>
                            <div class="mb-3">
                                <label class="form-label small fw-medium">Full Name <span class="text-danger">*</span></label>
                                <input type="text" id="umFullName" class="form-control" maxlength="150" required value="${escapeHtml(existing?.fullName || '')}">
                            </div>
                            <div class="mb-3">
                                <label class="form-label small fw-medium">Email <span class="text-danger">*</span></label>
                                <input type="email" id="umEmail" class="form-control" maxlength="255" required value="${escapeHtml(existing?.email || '')}">
                            </div>
                            <div class="mb-3">
                                <label class="form-label small fw-medium">Role <span class="text-danger">*</span></label>
                                <select id="umRole" class="form-select">
                                    ${['Admin', 'Agent', 'Requester'].map((r) => `
                                        <option value="${r}" ${(existing?.role || 'Requester') === r ? 'selected' : ''}>${r}</option>
                                    `).join('')}
                                </select>
                            </div>
                            <div class="mb-1">
                                <label class="form-label small fw-medium">${isEdit ? 'New Password (optional)' : 'Password *'}</label>
                                <input type="password" id="umPassword" class="form-control" minlength="8" ${isEdit ? '' : 'required'} placeholder="${isEdit ? 'Leave blank to keep existing password' : 'Minimum 8 characters'}">
                            </div>
                        </div>
                        <div class="modal-footer bg-light">
                            <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button>
                            <button type="submit" id="umSubmitBtn" class="btn btn-primary">${isEdit ? 'Save Changes' : 'Create User'}</button>
                        </div>
                    </form>
                </div>
            </div>
        </div>
    `;

    const modal = new bootstrap.Modal(document.getElementById('userModal'));
    modal.show();

    document.getElementById('userForm').addEventListener('submit', async (e) => {
        e.preventDefault();
        const errBox = document.getElementById('userModalError');
        const btn = document.getElementById('umSubmitBtn');
        errBox.classList.add('d-none');

        const passwordVal = document.getElementById('umPassword').value;
        const payload = isEdit
            ? {
                fullName: document.getElementById('umFullName').value.trim(),
                email: document.getElementById('umEmail').value.trim(),
                role: document.getElementById('umRole').value,
                newPassword: passwordVal || null
            }
            : {
                fullName: document.getElementById('umFullName').value.trim(),
                email: document.getElementById('umEmail').value.trim(),
                role: document.getElementById('umRole').value,
                password: passwordVal
            };

        btn.disabled = true;
        try {
            if (isEdit) {
                await apiRequest(`/users/${existing.id}`, { method: 'PUT', body: payload });
                showToast('User updated.');
            } else {
                await apiRequest('/users', { method: 'POST', body: payload });
                showToast('User created.');
            }
            modal.hide();
            onSaved();
        } catch (error) {
            errBox.textContent = error.message || 'Unable to save user.';
            errBox.classList.remove('d-none');
        } finally {
            btn.disabled = false;
        }
    });
}
