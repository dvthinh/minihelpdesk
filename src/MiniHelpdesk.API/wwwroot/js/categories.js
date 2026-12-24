import { apiRequest } from './api.js';
import {
    activeBadge,
    escapeHtml,
    formatDateShort,
    renderEmpty,
    renderError,
    renderLoading,
    showToast
} from './utils.js';

export async function renderCategoriesPage(container) {
    container.innerHTML = renderLoading('Loading categories...');

    try {
        const categories = await apiRequest('/categories');

        container.innerHTML = `
            <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
                <div>
                    <h3 class="h5 fw-bold mb-1">Categories</h3>
                    <p class="text-muted small mb-0">Organize tickets by department or issue type. Categories with tickets are deactivated rather than deleted.</p>
                </div>
                <button type="button" id="btnNewCategory" class="btn btn-primary">
                    <i class="bi bi-plus-lg me-1"></i>New Category
                </button>
            </div>

            <div class="mh-card overflow-hidden">
                ${categories.length === 0
                    ? renderEmpty('No categories found', 'Create your first category to classify tickets.')
                    : `
                        <div class="table-responsive">
                            <table class="table table-hover mb-0">
                                <thead>
                                    <tr>
                                        <th>Name</th>
                                        <th>Description</th>
                                        <th class="text-center">Tickets</th>
                                        <th>Status</th>
                                        <th>Created</th>
                                        <th class="text-end">Actions</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    ${categories.map((c) => `
                                        <tr>
                                            <td class="fw-semibold">${escapeHtml(c.name)}</td>
                                            <td class="small text-muted">${escapeHtml(c.description || '—')}</td>
                                            <td class="text-center"><span class="badge rounded-pill text-bg-light border text-dark">${c.ticketCount}</span></td>
                                            <td>${activeBadge(c.isActive)}</td>
                                            <td class="small text-muted">${escapeHtml(formatDateShort(c.createdAt))}</td>
                                            <td class="text-end text-nowrap">
                                                <button type="button" class="btn btn-sm btn-outline-secondary me-1 btn-edit-cat" data-id="${c.id}">
                                                    <i class="bi bi-pencil"></i> Edit
                                                </button>
                                                <button type="button" class="btn btn-sm ${c.isActive ? 'btn-outline-warning' : 'btn-outline-success'} btn-toggle-cat" data-id="${c.id}" data-active="${c.isActive}">
                                                    ${c.isActive ? 'Deactivate' : 'Activate'}
                                                </button>
                                            </td>
                                        </tr>
                                    `).join('')}
                                </tbody>
                            </table>
                        </div>
                    `}
            </div>
        `;

        document.getElementById('btnNewCategory').addEventListener('click', () => {
            openCategoryModal(null, () => renderCategoriesPage(container));
        });

        container.querySelectorAll('.btn-edit-cat').forEach((btn) => {
            btn.addEventListener('click', () => {
                const cat = categories.find((x) => String(x.id) === btn.dataset.id);
                if (cat) openCategoryModal(cat, () => renderCategoriesPage(container));
            });
        });

        container.querySelectorAll('.btn-toggle-cat').forEach((btn) => {
            btn.addEventListener('click', async () => {
                const id = btn.dataset.id;
                const nextActive = btn.dataset.active !== 'true';
                btn.disabled = true;
                try {
                    await apiRequest(`/categories/${id}/active`, {
                        method: 'PATCH',
                        body: { isActive: nextActive }
                    });
                    showToast(`Category ${nextActive ? 'activated' : 'deactivated'}.`);
                    renderCategoriesPage(container);
                } catch (error) {
                    showToast(error.message || 'Failed to update category.', 'danger');
                    btn.disabled = false;
                }
            });
        });
    } catch (error) {
        container.innerHTML = renderError(error.message || 'Failed to load categories.');
    }
}

function openCategoryModal(existing, onSaved) {
    const isEdit = Boolean(existing);
    const modalHost = document.getElementById('modalHost');
    modalHost.innerHTML = `
        <div class="modal fade" id="categoryModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-dialog-centered">
                <div class="modal-content border-0 shadow">
                    <div class="modal-header">
                        <h5 class="modal-title fw-bold">${isEdit ? 'Edit Category' : 'Create Category'}</h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <form id="categoryForm" novalidate>
                        <div class="modal-body">
                            <div id="catModalError" class="alert alert-danger d-none py-2 small"></div>
                            <div class="mb-3">
                                <label class="form-label small fw-medium">Name <span class="text-danger">*</span></label>
                                <input type="text" id="catName" class="form-control" maxlength="100" required value="${escapeHtml(existing?.name || '')}">
                            </div>
                            <div class="mb-1">
                                <label class="form-label small fw-medium">Description</label>
                                <textarea id="catDesc" class="form-control" rows="3" maxlength="500">${escapeHtml(existing?.description || '')}</textarea>
                            </div>
                        </div>
                        <div class="modal-footer bg-light">
                            <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button>
                            <button type="submit" id="catSubmitBtn" class="btn btn-primary">${isEdit ? 'Save Changes' : 'Create'}</button>
                        </div>
                    </form>
                </div>
            </div>
        </div>
    `;

    const modal = new bootstrap.Modal(document.getElementById('categoryModal'));
    modal.show();

    document.getElementById('categoryForm').addEventListener('submit', async (e) => {
        e.preventDefault();
        const errBox = document.getElementById('catModalError');
        const btn = document.getElementById('catSubmitBtn');
        errBox.classList.add('d-none');

        const payload = {
            name: document.getElementById('catName').value.trim(),
            description: document.getElementById('catDesc').value.trim() || null
        };

        btn.disabled = true;
        try {
            if (isEdit) {
                await apiRequest(`/categories/${existing.id}`, { method: 'PUT', body: payload });
                showToast('Category updated.');
            } else {
                await apiRequest('/categories', { method: 'POST', body: payload });
                showToast('Category created.');
            }
            modal.hide();
            onSaved();
        } catch (error) {
            errBox.textContent = error.message || 'Unable to save category.';
            errBox.classList.remove('d-none');
        } finally {
            btn.disabled = false;
        }
    });
}
