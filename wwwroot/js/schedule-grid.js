(function () {
    const form = document.getElementById('scMoveMeetingForm');
    if (!form) return;

    const canEdit = form.getAttribute('data-can-edit') === 'true';
    if (!canEdit) return;

    const errorEl = document.getElementById('scMoveError');
    const tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
    const token = tokenInput ? tokenInput.value : '';
    const moveUrl = form.getAttribute('data-move-url') || '';

    function showError(msg) {
        if (!errorEl) return;
        errorEl.textContent = msg || 'Move rejected.';
        errorEl.classList.remove('d-none');
    }

    function clearError() {
        if (!errorEl) return;
        errorEl.classList.add('d-none');
        errorEl.textContent = '';
    }

    document.querySelectorAll('.sc-meeting[draggable="true"]').forEach(el => {
        el.addEventListener('dragstart', (ev) => {
            clearError();
            const meetingId = el.getAttribute('data-meeting-id');
            if (!meetingId) return;
            ev.dataTransfer.setData('text/plain', meetingId);
            ev.dataTransfer.effectAllowed = 'move';
        });
    });

    document.querySelectorAll('.sc-drop-cell').forEach(cell => {
        cell.addEventListener('dragover', (ev) => {
            ev.preventDefault();
            cell.classList.add('sc-drag-over');
            ev.dataTransfer.dropEffect = 'move';
        });

        cell.addEventListener('dragleave', () => {
            cell.classList.remove('sc-drag-over');
        });

        cell.addEventListener('drop', async (ev) => {
            ev.preventDefault();
            cell.classList.remove('sc-drag-over');
            clearError();

            const meetingId = ev.dataTransfer.getData('text/plain');
            const day = cell.getAttribute('data-day');
            const slot = cell.getAttribute('data-slot');
            if (!meetingId || !day || !slot) return;

            const body = new URLSearchParams();
            body.append('__RequestVerificationToken', token);
            body.append('meetingId', meetingId);
            body.append('targetDayOfWeek', day);
            body.append('targetSlotStart', slot);

            try {
                const resp = await fetch(moveUrl, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8'
                    },
                    body: body.toString()
                });

                if (resp.ok) {
                    location.reload();
                    return;
                }

                let msg = 'Move rejected.';
                try {
                    const data = await resp.json();
                    if (data && data.error) msg = data.error;
                } catch {
                    // ignore
                }
                showError(msg);
            } catch {
                showError('Network error while moving meeting.');
            }
        });
    });
})();
