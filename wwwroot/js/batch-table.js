(function () {
    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('.sc-batch-modal').forEach(modal => {
            const batchId = modal.dataset.batchId;
            modal.querySelectorAll('.rt-check').forEach(ch => {
                ch.addEventListener('change', e => {
                    const rt = e.target.value;
                    const input = document.querySelector(`#addCourseModal-${batchId} .rt-hours[data-rt="${rt}"]`);
                    if (input) input.style.display = e.target.checked ? 'block' : 'none';
                });
            });
        });
    });

    function getUrls(batchId) {
        const modal = document.getElementById(`addCourseModal-${batchId}`) || document.querySelector('.sc-batch-modal');
        return modal ? modal.dataset : {};
    }

    window.submitAddCourse = async function (batchId) {
        const urls = getUrls(batchId);
        const form = document.querySelector('#addCourseForm-' + batchId);
        const fd = new FormData(form);
        const courseId = parseInt(fd.get('CourseId'));
        const instructorId = fd.get('InstructorId') || null;

        const roomTypeIds = [];
        const hours = {};
        document.querySelectorAll('#addCourseForm-' + batchId + ' .rt-check:checked').forEach(ch => {
            const id = parseInt(ch.value);
            roomTypeIds.push(id);
            const hrs = document.querySelector('#addCourseForm-' + batchId + ' .rt-hours[data-rt="' + id + '"]').value || 0;
            hours[id] = parseInt(hrs);
        });

        const resp = await fetch(urls.addCourseUrl || '', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ BatchId: batchId, CourseId: courseId, InstructorId: instructorId, RoomTypeIds: roomTypeIds, HoursPerRoomType: hours })
        });
        const j = await resp.json();
        if (j.success) location.reload();
        else alert('Failed: ' + JSON.stringify(j));
    };

    window.deleteBatch = async function (batchId) {
        if (!confirm('Delete batch and all its courses?')) return;
        const urls = getUrls(batchId);
        const r = await fetch(urls.deleteBatchUrl || '', { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: 'batchId=' + batchId });
        const j = await r.json();
        if (j.success) location.reload();
        else alert('Delete failed');
    };

    window.deleteCourse = async function (sectionId) {
        if (!confirm('Delete this course row?')) return;
        const urls = getUrls();
        const r = await fetch(urls.deleteCourseUrl || '', { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: 'sectionId=' + sectionId });
        const j = await r.json();
        if (j.success) location.reload();
        else alert('Delete failed');
    };

    window.openManageCourseModal = function (sectionId) {
        alert('Manage course row ' + sectionId + ' — you can implement a modal to edit room requirements & instructor here.');
    };
})();
