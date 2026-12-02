document.addEventListener('DOMContentLoaded', function () {
    const searchInput = document.getElementById('facultySearch');
    if (searchInput) {
        searchInput.addEventListener('input', function (e) {
            const term = (e.target.value || '').toLowerCase();
            document.querySelectorAll('.faculty-item').forEach(item => {
                const searchData = item.getAttribute('data-searchable') || '';
                item.style.display = searchData.includes(term) ? 'block' : 'none';
            });
        });
    }

    const editInstructorModal = document.getElementById('editInstructorModal');
    if (editInstructorModal) {
        editInstructorModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('editInstructorId').value = button.getAttribute('data-id');
            document.getElementById('editInstructorEmail').value = button.getAttribute('data-email');
            document.getElementById('editInstructorFirst').value = button.getAttribute('data-first');
            document.getElementById('editInstructorLast').value = button.getAttribute('data-last');
            document.getElementById('editInstructorDepartment').value = button.getAttribute('data-department');
            document.getElementById('editInstructorHours').value = button.getAttribute('data-hours');
        });
    }

    const deleteInstructorModal = document.getElementById('deleteInstructorModal');
    if (deleteInstructorModal) {
        deleteInstructorModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('deleteInstructorId').value = button.getAttribute('data-id');
            document.getElementById('deleteInstructorName').innerText = button.getAttribute('data-name');
        });
    }

    const availabilityModal = document.getElementById('availabilityModal');
    if (availabilityModal) {
        availabilityModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;

            const id = button.getAttribute('data-id');
            const name = button.getAttribute('data-name');
            const slotsCsv = button.getAttribute('data-slots') || '';

            document.getElementById('availabilityInstructorId').value = id;
            document.getElementById('availabilityInstructorName').innerText = name;

            const selected = new Set(slotsCsv
                .split(',')
                .map(s => (s || '').trim())
                .filter(s => s.length));

            availabilityModal.querySelectorAll('input[type="checkbox"][name="selectedSlots"]').forEach(cb => {
                cb.checked = selected.has(cb.value);
            });
        });
    }
});

window.openQualifyModal = function (id, name) {
    document.getElementById('targetInstructorId').value = id;
    document.getElementById('targetInstructorName').innerText = name;
    new bootstrap.Modal(document.getElementById('qualifyModal')).show();
};
