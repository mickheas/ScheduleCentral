(function () {
    function getConfig() {
        const root = document.getElementById('manageOfferingApp');
        return root ? root.dataset : {};
    }

    document.addEventListener('DOMContentLoaded', function () {
        const accordion = document.querySelector('[data-sc-accordion="true"]');
        if (!accordion) return;

        const isSingle = accordion.getAttribute('data-sc-accordion-single') === 'true';

        accordion.addEventListener('click', function (e) {
            const btn = e.target.closest('[data-sc-accordion-toggle]');
            if (!btn) return;

            e.preventDefault();
            const targetSelector = btn.getAttribute('data-sc-target');
            const targetPanel = document.querySelector(targetSelector);
            if (!targetPanel) return;

            const isExpanded = !btn.classList.contains('collapsed');

            if (isSingle && !isExpanded) {
                const allBtns = accordion.querySelectorAll('[data-sc-accordion-toggle]');
                const allPanels = accordion.querySelectorAll('.sc-accordion-panel');
                allBtns.forEach(b => b.classList.add('collapsed'));
                allPanels.forEach(p => $(p).slideUp(200));
            }

            if (isExpanded) {
                btn.classList.add('collapsed');
                $(targetPanel).slideUp(200);
            } else {
                btn.classList.remove('collapsed');
                $(targetPanel).slideDown(200);
            }
        });
    });

    window.getAntiForgeryToken = function () {
        return document.querySelector('#__antiForgery input[name="__RequestVerificationToken"]')?.value
            || document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
    };

    window.updateBatchSettings = async function (offeringBatchId) {
        const cfg = getConfig();
        const isExt = document.getElementById('batchIsExt_' + offeringBatchId)?.checked || false;
        const sectionCount = parseInt(document.getElementById('batchSectionCount_' + offeringBatchId)?.value || '1');
        const msgEl = document.getElementById('batchSettingsMsg_' + offeringBatchId);

        if (msgEl) {
            msgEl.textContent = 'Saving...';
            msgEl.className = 'badge bg-light text-primary border shadow-sm py-2';
        }

        try {
            const resp = await fetch(cfg.updateBatchUrl || '', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': window.getAntiForgeryToken() },
                body: JSON.stringify({ offeringBatchId, isExtension: isExt, sectionCount })
            });

            if (resp.ok) {
                if (msgEl) {
                    msgEl.textContent = 'Saved';
                    msgEl.className = 'badge bg-success-subtle text-success border border-success-subtle py-2';
                    setTimeout(() => {
                        msgEl.textContent = 'Ready';
                        msgEl.className = 'badge bg-white text-success border shadow-sm py-2';
                    }, 2000);
                }
                return;
            }
            const msg = (await resp.json())?.error || 'Failed';
            if (msgEl) {
                msgEl.textContent = msg;
                msgEl.className = 'badge bg-danger-subtle text-danger border border-danger-subtle py-2';
            }
        } catch {
            if (msgEl) msgEl.textContent = 'Network Error';
        }
    };

    window.submitAddBatch = async function () {
        const cfg = getConfig();
        const offeringId = parseInt(cfg.offeringId || '0', 10);
        const yl = parseInt(document.getElementById('batchYearLevel').value);
        const sem = document.getElementById('batchSemester').value;
        const name = document.getElementById('batchName').value;
        const body = new URLSearchParams({ offeringId, yearLevel: yl, semester: sem, batchName: name });

        const resp = await fetch(cfg.addBatchUrl || '', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8' },
            body: body.toString()
        });
        const json = await resp.json();
        if (json.success) location.reload();
        else alert(json.error || 'Error');
    };

    window.submitAddCourse = async function (batchId) {
        const cfg = getConfig();
        const form = document.querySelector('#addCourseForm-' + batchId);
        if (!form) return;
        const fd = new FormData(form);
        const roomTypeIds = [];
        const hours = {};

        form.querySelectorAll('.rt-check:checked').forEach(ch => {
            const id = parseInt(ch.value);
            roomTypeIds.push(id);
            hours[id] = parseInt(form.querySelector('.rt-hours[data-rt="' + id + '"]').value || 0);
        });

        const payload = {
            BatchId: batchId,
            CourseId: parseInt(fd.get('CourseId')),
            InstructorId: fd.get('InstructorId') || null,
            RoomTypeIds: roomTypeIds,
            HoursPerRoomType: hours
        };

        const resp = await fetch(cfg.addCourseUrl || '', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        const j = await resp.json();
        if (j.success) location.reload();
        else alert(j.error || 'Error');
    };

    window.deleteBatch = async function (batchId) {
        if (!confirm('Delete batch and all courses?')) return;
        const cfg = getConfig();
        const r = await fetch(cfg.deleteBatchUrl || '', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: 'batchId=' + batchId
        });
        if ((await r.json()).success) location.reload();
        else alert('Failed');
    };

    window.deleteCourse = async function (sectionId) {
        if (!confirm('Remove course?')) return;
        const cfg = getConfig();
        const r = await fetch(cfg.deleteCourseUrl || '', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: 'sectionId=' + sectionId
        });
        if ((await r.json()).success) location.reload();
        else alert('Failed');
    };
})();
